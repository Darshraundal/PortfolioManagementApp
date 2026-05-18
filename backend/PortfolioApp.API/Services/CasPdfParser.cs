using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace PortfolioApp.API.Services;

public class CasPdfParser
{
    private readonly ILogger<CasPdfParser> _logger;

    public CasPdfParser(ILogger<CasPdfParser> logger)
    {
        _logger = logger;
    }

    public Task<CasParseResult?> ParseAsync(byte[] pdfBytes, string? password = null)
    {
        foreach (var pwd in BuildPasswordList(password))
        {
            try
            {
                var result = TryParse(pdfBytes, pwd);
                if (result != null)
                    return Task.FromResult<CasParseResult?>(result);
            }
            catch (Exception ex) when (IsPasswordError(ex))
            {
                _logger.LogDebug("Password attempt failed, trying next");
            }
        }

        _logger.LogWarning("Could not open CAS PDF — all password attempts exhausted");
        return Task.FromResult<CasParseResult?>(null);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static List<string?> BuildPasswordList(string? userSupplied)
    {
        var list = new List<string?>();
        if (!string.IsNullOrEmpty(userSupplied))
            list.Add(userSupplied);
        list.Add(string.Empty);
        list.Add(null);
        return list;
    }

    private static bool IsPasswordError(Exception ex)
    {
        var msg = ex.Message + (ex.InnerException?.Message ?? "");
        return msg.Contains("password", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("encrypted", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("decrypt", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("security", StringComparison.OrdinalIgnoreCase);
    }

    // ── Core parsing ─────────────────────────────────────────────────────────

    private CasParseResult? TryParse(byte[] pdfBytes, string? password)
    {
        var options = new ParsingOptions();
        if (!string.IsNullOrEmpty(password))
            options.Password = password;

        using var doc = PdfDocument.Open(pdfBytes, options);

        var sb = new StringBuilder();
        foreach (var page in doc.GetPages())
            sb.AppendLine(ContentOrderTextExtractor.GetText(page));

        var text = sb.ToString();
        if (string.IsNullOrWhiteSpace(text))
            return null;

        _logger.LogDebug("CAS PDF extracted {Chars} characters", text.Length);

        return ParseCasText(text);
    }

    private static CasParseResult ParseCasText(string text)
    {
        var result = new CasParseResult
        {
            InvestorName = ExtractInvestorName(text),
            PanMasked = ExtractMaskedPan(text),
            Folios = ExtractFolios(text)
        };
        return result;
    }

    // ── Investor info ─────────────────────────────────────────────────────────

    private static string? ExtractInvestorName(string text)
    {
        // CAMS: "INVESTOR'S NAME  : John Doe"
        // KFintech: "Dear John Doe,"
        var m = Regex.Match(text,
            @"INVESTOR'?S?\s+NAME\s*[:\-]\s*(.+?)(?:\r?\n|PAN\b)",
            RegexOptions.IgnoreCase);
        if (m.Success)
            return m.Groups[1].Value.Trim();

        m = Regex.Match(text, @"^Dear\s+(.+?),", RegexOptions.IgnoreCase | RegexOptions.Multiline);
        if (m.Success)
            return m.Groups[1].Value.Trim();

        return null;
    }

    private static string? ExtractMaskedPan(string text)
    {
        var m = Regex.Match(text, @"PAN\s*[:\-]?\s*([A-Z]{5}\d{4}[A-Z])\b", RegexOptions.IgnoreCase);
        if (!m.Success) return null;

        var pan = m.Groups[1].Value.ToUpper();
        return pan[..5] + "****" + pan[9];
    }

    // ── Scheme / folio extraction ─────────────────────────────────────────────

    private static List<CasFolio> ExtractFolios(string text)
    {
        var folios = new List<CasFolio>();

        // Each scheme block is identified by an ISIN line.
        // We scan all ISIN occurrences and grab context around each.
        var isinPattern = new Regex(
            @"ISIN\s*[:\-]?\s*(IN[A-Z0-9]{10})",
            RegexOptions.IgnoreCase);

        var isinMatches = isinPattern.Matches(text);

        for (var i = 0; i < isinMatches.Count; i++)
        {
            var isinMatch = isinMatches[i];
            var isin = isinMatch.Groups[1].Value.ToUpper();

            // Scheme name: scan backwards from ISIN line for a non-empty non-metadata line
            var schemeName = ExtractSchemeName(text, isinMatch.Index);
            if (string.IsNullOrEmpty(schemeName))
                continue;

            // Context after the ISIN: up to next ISIN or 3000 chars
            var contextStart = isinMatch.Index;
            var contextEnd = i + 1 < isinMatches.Count
                ? isinMatches[i + 1].Index
                : Math.Min(contextStart + 3000, text.Length);
            var context = text[contextStart..contextEnd];

            var units = ExtractClosingBalance(context);
            var (nav, value) = ExtractNavAndValue(context);

            folios.Add(new CasFolio
            {
                SchemeName = CleanSchemeName(schemeName),
                Isin = isin,
                Units = units,
                Nav = nav,
                Value = value
            });
        }

        return folios;
    }

    private static string? ExtractSchemeName(string text, int isinPosition)
    {
        // Get up to 600 chars before the ISIN line
        var start = Math.Max(0, isinPosition - 600);
        var before = text[start..isinPosition];

        // Split into lines, take from the end, skip blank/metadata lines
        var skipPatterns = new Regex(
            @"^\s*(Folio|PAN|KYC|Registrar|ISIN|Date|Transaction|Opening|Closing|Market|Valuation|Rs\.|Dear|Address|Statement|Nominee|Mobile|Email|\d{2}[\-\/]\w+[\-\/]\d{4})",
            RegexOptions.IgnoreCase);

        var lines = before.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 4)
            .Reverse()
            .ToArray();

        foreach (var line in lines)
        {
            if (!skipPatterns.IsMatch(line) && !Regex.IsMatch(line, @"^\d+[\.\)]\s*$"))
                return line;
        }

        return null;
    }

    private static string CleanSchemeName(string name)
    {
        // Remove leading/trailing junk, normalise spaces
        name = Regex.Replace(name, @"\s+", " ").Trim();
        // Remove trailing punctuation like ':'
        name = name.TrimEnd(':', '-', '.', ',');
        return name;
    }

    // ── Balance & NAV extraction ──────────────────────────────────────────────

    private static decimal ExtractClosingBalance(string context)
    {
        // "Closing Balance  150.123 Units" or "Closing Balance (DD-Mmm-YYYY) 150.123"
        var patterns = new[]
        {
            @"Closing\s+Balance[^0-9]*(\d[\d,]*\.?\d*)\s*(?:Units?)?",
            @"Closing\s+Bal\.?\s+(\d[\d,]*\.?\d*)"
        };

        foreach (var pattern in patterns)
        {
            var m = Regex.Match(context, pattern, RegexOptions.IgnoreCase);
            if (m.Success && decimal.TryParse(
                m.Groups[1].Value.Replace(",", ""),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out var units))
            {
                return units;
            }
        }

        return 0;
    }

    private static (decimal nav, decimal value) ExtractNavAndValue(string context)
    {
        // CAMS format: "Market Value as on DD-Mmm-YYYY (NAV : Rs. 123.456) : Rs. 18,518.40"
        var camsMarket = Regex.Match(context,
            @"Market\s+Value[^(]*\(NAV\s*:\s*Rs?\.?\s*([\d,]+\.?\d*)\)\s*:\s*Rs?\.?\s*([\d,]+\.?\d*)",
            RegexOptions.IgnoreCase);
        if (camsMarket.Success)
        {
            Parse2(camsMarket, out var nav, out var val);
            return (nav, val);
        }

        // Alt CAMS: "Market Value as on DD (NAV : Rs 123.456) : Rs 18518.40"
        var camsMarket2 = Regex.Match(context,
            @"Market\s+Value[^\r\n]*NAV[^\d]*([\d,]+\.?\d*)[^\r\n]*([\d,]+\.?\d*)",
            RegexOptions.IgnoreCase);
        if (camsMarket2.Success)
        {
            Parse2(camsMarket2, out var nav, out var val);
            return (nav, val);
        }

        // KFintech: "Valuation : 50.000 Units @ Rs.123.456 = Rs.6172.80"
        var kfin = Regex.Match(context,
            @"Valuation\s*:.*?@\s*Rs?\.?\s*([\d,]+\.?\d*)\s*=\s*Rs?\.?\s*([\d,]+\.?\d*)",
            RegexOptions.IgnoreCase);
        if (kfin.Success)
        {
            Parse2(kfin, out var nav, out var val);
            return (nav, val);
        }

        // Generic fallback: NAV then value on separate lines
        var navM = Regex.Match(context, @"NAV[^\d]*([\d,]+\.?\d*)", RegexOptions.IgnoreCase);
        var valM = Regex.Match(context, @"(?:Market\s+Value|Valuation|Value)[^\d]*([\d,]+\.?\d*)", RegexOptions.IgnoreCase);

        decimal navFallback = 0, valueFallback = 0;
        if (navM.Success) ParseDecimal(navM.Groups[1].Value, out navFallback);
        if (valM.Success) ParseDecimal(valM.Groups[1].Value, out valueFallback);

        return (navFallback, valueFallback);
    }

    private static void Parse2(Match m, out decimal first, out decimal second)
    {
        ParseDecimal(m.Groups[1].Value, out first);
        ParseDecimal(m.Groups[2].Value, out second);
    }

    private static void ParseDecimal(string raw, out decimal result)
    {
        decimal.TryParse(raw.Replace(",", ""),
            System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture,
            out result);
    }
}
