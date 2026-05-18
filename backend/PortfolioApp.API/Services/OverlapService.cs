using Microsoft.EntityFrameworkCore;
using PortfolioApp.API.Data;
using PortfolioApp.API.Models.DTOs.Overlap;
using PortfolioApp.API.Models.Entities;

namespace PortfolioApp.API.Services;

public class OverlapService
{
    private readonly AppDbContext _db;
    private readonly MfApiService _mfApi;
    private readonly ILogger<OverlapService> _logger;

    public OverlapService(AppDbContext db, MfApiService mfApi, ILogger<OverlapService> logger)
    {
        _db = db;
        _mfApi = mfApi;
        _logger = logger;
    }

    public async Task<OverlapResultDto> AnalyzeAsync(List<string> schemeCodes)
    {
        if (schemeCodes.Count < 2)
            throw new ArgumentException("At least 2 funds are required for overlap analysis.");

        var schemesDistinct = schemeCodes.Distinct().ToList();

        // Load holdings from DB for each fund
        var allHoldings = await _db.FundHoldings
            .Where(h => schemesDistinct.Contains(h.SchemeCode))
            .ToListAsync();

        var holdingsByFund = schemesDistinct.ToDictionary(
            code => code,
            code => allHoldings.Where(h => h.SchemeCode == code).ToList()
        );

        var missingFunds = schemesDistinct.Where(c => holdingsByFund[c].Count == 0).ToList();
        if (missingFunds.Count > 0)
            throw new KeyNotFoundException(
                $"No holdings data found for: {string.Join(", ", missingFunds)}. " +
                "Please use the /api/overlap/seed endpoint to load fund data first.");

        // Load scheme names
        var schemeNames = await _db.MutualFundSchemes
            .Where(s => schemesDistinct.Contains(s.SchemeCode))
            .ToDictionaryAsync(s => s.SchemeCode, s => s.SchemeName);

        // Pairwise overlap calculation
        var pairs = new List<PairOverlapDto>();
        for (int i = 0; i < schemesDistinct.Count - 1; i++)
        {
            for (int j = i + 1; j < schemesDistinct.Count; j++)
            {
                var codeA = schemesDistinct[i];
                var codeB = schemesDistinct[j];
                var mapA = holdingsByFund[codeA].ToDictionary(h => h.StockName, h => h.Percentage);
                var mapB = holdingsByFund[codeB].ToDictionary(h => h.StockName, h => h.Percentage);

                var common = mapA.Keys.Intersect(mapB.Keys).ToList();
                decimal overlap = common.Sum(s => Math.Min(mapA[s], mapB[s]));

                pairs.Add(new PairOverlapDto
                {
                    Fund1Code = codeA,
                    Fund2Code = codeB,
                    Fund1Name = schemeNames.GetValueOrDefault(codeA, codeA),
                    Fund2Name = schemeNames.GetValueOrDefault(codeB, codeB),
                    OverlapPercent = Math.Round(overlap, 2),
                    CommonStocks = common.Count
                });
            }
        }

        var avgOverlap = pairs.Count > 0 ? pairs.Average(p => p.OverlapPercent) : 0;
        var score = Math.Max(0, Math.Min(100, (int)Math.Round(100 - avgOverlap)));

        // Stocks present in ALL selected funds
        var stocksInAll = schemesDistinct
            .Select(code => holdingsByFund[code].Select(h => h.StockName).ToHashSet())
            .Aggregate((a, b) => { a.IntersectWith(b); return a; });

        // Common holdings (appears in at least 2 funds for better UX)
        var allStockNames = holdingsByFund.Values
            .SelectMany(h => h.Select(x => x.StockName))
            .GroupBy(s => s)
            .Where(g => g.Count() >= 2)
            .Select(g => g.Key)
            .ToList();

        var commonHoldings = allStockNames.Select(stock =>
        {
            var sample = allHoldings.First(h => h.StockName == stock);
            return new CommonHoldingDto
            {
                StockName = stock,
                Sector = sample.Sector,
                WeightByFund = schemesDistinct.ToDictionary(
                    code => code,
                    code => holdingsByFund[code].FirstOrDefault(h => h.StockName == stock)?.Percentage ?? 0)
            };
        })
        .OrderByDescending(h => h.WeightByFund.Values.Average())
        .Take(25)
        .ToList();

        // Sector concentration — average weight per sector across all funds
        var sectorConcentration = allHoldings
            .Where(h => !string.IsNullOrEmpty(h.Sector))
            .GroupBy(h => h.Sector!)
            .Select(g => new SectorWeightDto
            {
                Sector = g.Key,
                TotalWeight = Math.Round(g.Average(h => h.Percentage), 2)
            })
            .OrderByDescending(s => s.TotalWeight)
            .Take(10)
            .ToList();

        var fundSummaries = schemesDistinct.Select(code => new FundSummaryDto
        {
            SchemeCode = code,
            SchemeName = schemeNames.GetValueOrDefault(code, $"Fund {code}"),
            TotalHoldings = holdingsByFund[code].Count
        }).ToList();

        return new OverlapResultDto
        {
            DiversificationScore = score,
            DiversificationLabel = score >= 70 ? "High" : score >= 40 ? "Moderate" : "Low",
            TotalUniqueStocks = holdingsByFund.Values
                .SelectMany(h => h.Select(x => x.StockName)).Distinct().Count(),
            TotalCommonStocks = stocksInAll.Count,
            Funds = fundSummaries,
            PairwiseOverlaps = pairs,
            CommonHoldings = commonHoldings,
            SectorConcentration = sectorConcentration
        };
    }

    // ── Seed popular funds with realistic holdings data ─────────────────────
    public async Task<int> SeedFundHoldingsAsync()
    {
        var seeded = 0;
        foreach (var fund in SeedData.Funds)
        {
            var exists = await _db.FundHoldings.AnyAsync(h => h.SchemeCode == fund.SchemeCode);
            if (exists) continue;

            var holdings = fund.Holdings.Select(h => new FundHolding
            {
                SchemeCode = fund.SchemeCode,
                StockName  = h.Stock,
                Percentage = h.Weight,
                Sector     = h.Sector,
                AsOfDate   = new DateOnly(2025, 3, 31)
            }).ToList();

            _db.FundHoldings.AddRange(holdings);

            // Cache scheme name too
            var exists2 = await _db.MutualFundSchemes.AnyAsync(s => s.SchemeCode == fund.SchemeCode);
            if (!exists2)
            {
                _db.MutualFundSchemes.Add(new MutualFundScheme
                {
                    SchemeCode = fund.SchemeCode,
                    SchemeName = fund.SchemeName,
                    FundHouse  = fund.FundHouse,
                    Category   = fund.Category,
                    UpdatedAt  = DateTime.UtcNow
                });
            }

            seeded++;
            _logger.LogInformation("Seeded holdings for {Name}", fund.SchemeName);
        }

        if (seeded > 0) await _db.SaveChangesAsync();
        return seeded;
    }

    // ── Holdings data for user portfolio funds + popular overlap-analysis funds ─
    private static class SeedData
    {
        public static readonly List<FundSeed> Funds = new()
        {
            // ── User's actual portfolio funds ──────────────────────────────────

            new FundSeed("118473", "Bandhan ELSS Tax Saver Fund - Direct Plan Growth", "Bandhan", "ELSS",
            [
                ("HDFC Bank Ltd","Financial Services",7.50m),
                ("ICICI Bank Ltd","Financial Services",6.50m),
                ("Reliance Industries","Energy",5.80m),
                ("Infosys Ltd","Technology",5.30m),
                ("Axis Bank Ltd","Financial Services",4.50m),
                ("Larsen & Toubro Ltd","Industrials",4.00m),
                ("TCS Ltd","Technology",3.80m),
                ("Bajaj Finance Ltd","Financial Services",3.50m),
                ("Kotak Mahindra Bank","Financial Services",3.00m),
                ("Hindustan Unilever","Consumer Staples",2.80m),
                ("Sun Pharmaceutical","Healthcare",2.50m),
                ("Bharti Airtel","Telecom",2.30m),
                ("ITC Ltd","Consumer Staples",2.20m),
                ("Titan Company Ltd","Consumer Durables",2.00m),
                ("Maruti Suzuki India","Consumer Durables",1.90m),
                ("HCL Technologies","Technology",1.80m),
                ("UltraTech Cement","Materials",1.70m),
                ("NTPC Ltd","Utilities",1.50m),
                ("Asian Paints Ltd","Materials",1.40m),
                ("SBI Ltd","Financial Services",1.30m),
            ]),

            new FundSeed("152925", "Groww Nifty India Defence ETF FOF - Direct Plan Growth", "Groww", "Thematic",
            [
                ("Hindustan Aeronautics Ltd","Industrials",21.50m),
                ("Bharat Electronics Ltd","Industrials",18.20m),
                ("Bharat Dynamics Ltd","Industrials",12.40m),
                ("Mazagon Dock Shipbuilders","Industrials",9.20m),
                ("Data Patterns India","Industrials",7.00m),
                ("Solar Industries India","Materials",6.50m),
                ("Garden Reach Shipbuilders","Industrials",5.00m),
                ("Cochin Shipyard","Industrials",4.00m),
                ("MTAR Technologies","Industrials",3.50m),
                ("Astra Microwave Products","Industrials",3.00m),
                ("Paras Defence & Space Technologies","Industrials",2.50m),
                ("DCX Systems","Industrials",2.00m),
                ("Apollo Micro Systems","Industrials",1.80m),
                ("Zen Technologies","Industrials",1.50m),
                ("Bharat Forge","Industrials",1.20m),
            ]),

            new FundSeed("118968", "HDFC Balanced Advantage Fund - Direct Plan Growth", "HDFC", "Hybrid",
            [
                ("HDFC Bank Ltd","Financial Services",7.00m),
                ("ICICI Bank Ltd","Financial Services",6.00m),
                ("Reliance Industries","Energy",5.50m),
                ("Infosys Ltd","Technology",4.50m),
                ("Axis Bank Ltd","Financial Services",4.00m),
                ("Larsen & Toubro Ltd","Industrials",3.80m),
                ("TCS Ltd","Technology",3.30m),
                ("Bajaj Finance Ltd","Financial Services",2.80m),
                ("Kotak Mahindra Bank","Financial Services",2.50m),
                ("SBI Ltd","Financial Services",2.30m),
                ("HCL Technologies","Technology",2.00m),
                ("Bharti Airtel","Telecom",1.90m),
                ("Hindustan Unilever","Consumer Staples",1.80m),
                ("ITC Ltd","Consumer Staples",1.60m),
                ("Sun Pharmaceutical","Healthcare",1.50m),
                ("Maruti Suzuki India","Consumer Durables",1.40m),
                ("NTPC Ltd","Utilities",1.20m),
                ("Titan Company Ltd","Consumer Durables",1.10m),
                ("Asian Paints Ltd","Materials",1.00m),
                ("Tata Motors Ltd","Consumer Durables",0.90m),
            ]),

            new FundSeed("118950", "HDFC Focused Fund - Direct Plan Growth", "HDFC", "Focused",
            [
                ("HDFC Bank Ltd","Financial Services",8.50m),
                ("ICICI Bank Ltd","Financial Services",7.50m),
                ("Reliance Industries","Energy",7.00m),
                ("Infosys Ltd","Technology",6.00m),
                ("Larsen & Toubro Ltd","Industrials",5.50m),
                ("Axis Bank Ltd","Financial Services",5.00m),
                ("TCS Ltd","Technology",4.50m),
                ("Bajaj Finance Ltd","Financial Services",4.00m),
                ("Maruti Suzuki India","Consumer Durables",3.80m),
                ("SBI Ltd","Financial Services",3.50m),
                ("Kotak Mahindra Bank","Financial Services",3.00m),
                ("Bharti Airtel","Telecom",2.80m),
                ("HCL Technologies","Technology",2.50m),
                ("ITC Ltd","Consumer Staples",2.30m),
                ("Sun Pharmaceutical","Healthcare",2.00m),
                ("Tata Motors Ltd","Consumer Durables",1.80m),
                ("NTPC Ltd","Utilities",1.60m),
                ("Hindustan Unilever","Consumer Staples",1.50m),
                ("UltraTech Cement","Materials",1.30m),
                ("Asian Paints Ltd","Materials",1.20m),
            ]),

            new FundSeed("118989", "HDFC Mid Cap Opportunities Fund - Direct Plan Growth", "HDFC", "Mid Cap",
            [
                ("Cholamandalam Investment","Financial Services",4.20m),
                ("Persistent Systems Ltd","Technology",4.00m),
                ("Max Healthcare Institute","Healthcare",3.80m),
                ("Indian Hotels Company","Consumer Services",3.50m),
                ("Cummins India","Industrials",3.20m),
                ("Divi's Laboratories","Healthcare",3.00m),
                ("Voltas Ltd","Consumer Durables",2.80m),
                ("Sundaram Finance","Financial Services",2.50m),
                ("Coforge Ltd","Technology",2.30m),
                ("Apollo Hospitals Enterprise","Healthcare",2.20m),
                ("Mphasis Ltd","Technology",2.00m),
                ("SKF India","Industrials",1.90m),
                ("Schaeffler India","Industrials",1.80m),
                ("Supreme Industries","Materials",1.70m),
                ("Trent Ltd","Consumer Discretionary",1.60m),
                ("PI Industries","Materials",1.50m),
                ("Tube Investments of India","Industrials",1.40m),
                ("Bharat Forge","Industrials",1.30m),
                ("Crompton Greaves Consumer Electricals","Consumer Durables",1.20m),
                ("CG Power & Industrial Solutions","Industrials",1.10m),
            ]),

            new FundSeed("120586", "ICICI Prudential Large Cap Fund - Direct Plan Growth", "ICICI Prudential", "Large Cap",
            [
                ("HDFC Bank Ltd","Financial Services",8.50m),
                ("ICICI Bank Ltd","Financial Services",8.00m),
                ("Reliance Industries","Energy",7.50m),
                ("Infosys Ltd","Technology",6.50m),
                ("Larsen & Toubro Ltd","Industrials",5.50m),
                ("Axis Bank Ltd","Financial Services",5.00m),
                ("TCS Ltd","Technology",4.50m),
                ("Bharti Airtel","Telecom",4.00m),
                ("Maruti Suzuki India","Consumer Durables",3.50m),
                ("Kotak Mahindra Bank","Financial Services",3.00m),
                ("HCL Technologies","Technology",2.80m),
                ("ITC Ltd","Consumer Staples",2.50m),
                ("Bajaj Finance Ltd","Financial Services",2.30m),
                ("SBI Ltd","Financial Services",2.00m),
                ("Sun Pharmaceutical","Healthcare",1.90m),
                ("NTPC Ltd","Utilities",1.70m),
                ("Hindustan Unilever","Consumer Staples",1.50m),
                ("Titan Company Ltd","Consumer Durables",1.40m),
                ("Asian Paints Ltd","Materials",1.30m),
                ("UltraTech Cement","Materials",1.20m),
            ]),

            new FundSeed("143874", "ICICI Prudential Pharma Healthcare and Diagnostics Fund Direct Growth", "ICICI Prudential", "Sectoral",
            [
                ("Sun Pharmaceutical","Healthcare",10.50m),
                ("Divi's Laboratories","Healthcare",8.80m),
                ("Dr Reddy's Laboratories","Healthcare",8.00m),
                ("Cipla Ltd","Healthcare",7.20m),
                ("Apollo Hospitals Enterprise","Healthcare",6.50m),
                ("Lupin Ltd","Healthcare",5.50m),
                ("Syngene International","Healthcare",4.80m),
                ("Max Healthcare Institute","Healthcare",4.20m),
                ("Biocon Ltd","Healthcare",3.80m),
                ("Abbott India","Healthcare",3.20m),
                ("Torrent Pharmaceuticals","Healthcare",2.80m),
                ("Fortis Healthcare","Healthcare",2.50m),
                ("Mankind Pharma","Healthcare",2.20m),
                ("Alkem Laboratories","Healthcare",2.00m),
                ("Metropolis Healthcare","Healthcare",1.80m),
                ("Thyrocare Technologies","Healthcare",1.50m),
                ("Natco Pharma","Healthcare",1.30m),
                ("Ipca Laboratories","Healthcare",1.20m),
                ("Eris Lifesciences","Healthcare",1.00m),
                ("Poly Medicure","Healthcare",0.90m),
            ]),

            new FundSeed("135781", "Mirae Asset ELSS Tax Saver Fund - Direct Plan", "Mirae Asset", "ELSS",
            [
                ("HDFC Bank Ltd","Financial Services",8.20m),
                ("ICICI Bank Ltd","Financial Services",7.50m),
                ("Infosys Ltd","Technology",6.80m),
                ("Reliance Industries","Energy",6.20m),
                ("Axis Bank Ltd","Financial Services",5.50m),
                ("TCS Ltd","Technology",4.80m),
                ("Larsen & Toubro Ltd","Industrials",4.30m),
                ("Bajaj Finance Ltd","Financial Services",3.80m),
                ("Kotak Mahindra Bank","Financial Services",3.30m),
                ("HCL Technologies","Technology",3.00m),
                ("Bharti Airtel","Telecom",2.80m),
                ("Maruti Suzuki India","Consumer Durables",2.50m),
                ("ITC Ltd","Consumer Staples",2.20m),
                ("Sun Pharmaceutical","Healthcare",2.00m),
                ("Hindustan Unilever","Consumer Staples",1.80m),
                ("NTPC Ltd","Utilities",1.70m),
                ("UltraTech Cement","Materials",1.50m),
                ("Asian Paints Ltd","Materials",1.40m),
                ("Titan Company Ltd","Consumer Durables",1.30m),
                ("SBI Ltd","Financial Services",1.20m),
            ]),

            new FundSeed("127042", "Motilal Oswal Midcap Fund - Direct Plan Growth", "Motilal Oswal", "Mid Cap",
            [
                ("Coforge Ltd","Technology",5.50m),
                ("Persistent Systems Ltd","Technology",5.00m),
                ("Zomato Ltd","Consumer Services",4.80m),
                ("Polycab India","Industrials",4.50m),
                ("Dixon Technologies","Consumer Durables",4.20m),
                ("Kaynes Technology India","Technology",3.80m),
                ("Kalyan Jewellers India","Consumer Discretionary",3.50m),
                ("KEI Industries","Industrials",3.20m),
                ("Cummins India","Industrials",3.00m),
                ("Inox Wind Energy","Utilities",2.80m),
                ("Cholamandalam Investment","Financial Services",2.50m),
                ("Delhivery Ltd","Industrials",2.30m),
                ("Tube Investments of India","Industrials",2.20m),
                ("SBI Life Insurance","Financial Services",2.00m),
                ("Trent Ltd","Consumer Discretionary",1.80m),
                ("Voltas Ltd","Consumer Durables",1.70m),
                ("Blue Star Ltd","Consumer Durables",1.60m),
                ("Max Healthcare Institute","Healthcare",1.50m),
                ("Lemon Tree Hotels","Consumer Services",1.40m),
                ("Sona BLW Precision Forgings","Consumer Durables",1.30m),
            ]),

            new FundSeed("145552", "Motilal Oswal Nasdaq 100 Fund of Fund - Direct Plan Growth", "Motilal Oswal", "International",
            [
                ("Apple Inc","Technology",11.50m),
                ("Microsoft Corporation","Technology",10.20m),
                ("NVIDIA Corporation","Technology",9.00m),
                ("Alphabet Inc","Technology",5.20m),
                ("Amazon.com Inc","Consumer Services",5.00m),
                ("Meta Platforms Inc","Technology",4.80m),
                ("Broadcom Inc","Technology",3.20m),
                ("Tesla Inc","Consumer Durables",2.80m),
                ("Costco Wholesale","Consumer Staples",2.50m),
                ("Netflix Inc","Consumer Services",2.20m),
                ("Adobe Inc","Technology",2.00m),
                ("Advanced Micro Devices","Technology",1.80m),
                ("Linde PLC","Materials",1.60m),
                ("PepsiCo Inc","Consumer Staples",1.50m),
                ("Qualcomm Inc","Technology",1.30m),
                ("Intel Corporation","Technology",1.20m),
                ("Booking Holdings","Consumer Services",1.10m),
                ("Intuit Inc","Technology",1.00m),
                ("Airbnb Inc","Consumer Services",0.90m),
                ("CSX Corporation","Industrials",0.80m),
            ]),

            new FundSeed("118650", "Nippon India Multi Cap Fund - Direct Growth Plan", "Nippon India", "Multi Cap",
            [
                ("HDFC Bank Ltd","Financial Services",5.80m),
                ("ICICI Bank Ltd","Financial Services",5.30m),
                ("Reliance Industries","Energy",4.80m),
                ("Infosys Ltd","Technology",4.30m),
                ("Larsen & Toubro Ltd","Industrials",3.80m),
                ("Axis Bank Ltd","Financial Services",3.50m),
                ("TCS Ltd","Technology",3.20m),
                ("Bajaj Finance Ltd","Financial Services",2.80m),
                ("Kotak Mahindra Bank","Financial Services",2.50m),
                ("Sun Pharmaceutical","Healthcare",2.30m),
                ("KPIT Technologies","Technology",2.20m),
                ("Persistent Systems Ltd","Technology",2.00m),
                ("Polycab India","Industrials",1.90m),
                ("Kajaria Ceramics","Consumer Durables",1.80m),
                ("Cholamandalam Investment","Financial Services",1.70m),
                ("Bharat Electronics Ltd","Industrials",1.60m),
                ("Max Healthcare Institute","Healthcare",1.50m),
                ("Zomato Ltd","Consumer Services",1.40m),
                ("ITC Ltd","Consumer Staples",1.30m),
                ("Muthoot Finance","Financial Services",1.20m),
            ]),

            new FundSeed("118778", "Nippon India Small Cap Fund - Direct Growth Plan", "Nippon India", "Small Cap",
            [
                ("KPIT Technologies","Technology",3.45m),
                ("Apar Industries","Industrials",3.20m),
                ("Cera Sanitaryware","Consumer Durables",2.98m),
                ("Techno Electric & Engineering","Industrials",2.85m),
                ("Kaynes Technology India","Technology",2.72m),
                ("Bharat Dynamics Ltd","Industrials",2.65m),
                ("Persistent Systems Ltd","Technology",2.55m),
                ("Aarti Industries","Materials",2.42m),
                ("Thomas Cook (India)","Consumer Services",2.30m),
                ("Welspun Corp","Materials",2.18m),
                ("Kirloskar Brothers","Industrials",2.10m),
                ("Garware Technical Fibres","Materials",2.00m),
                ("Radico Khaitan","Consumer Staples",1.92m),
                ("Trident Ltd","Materials",1.85m),
                ("Indo Count Industries","Consumer Durables",1.78m),
                ("Bharat Electronics Ltd","Industrials",1.70m),
                ("HDFC Bank Ltd","Financial Services",1.65m),
                ("Can Fin Homes","Financial Services",1.58m),
                ("Grindwell Norton","Industrials",1.50m),
                ("Tata Elxsi","Technology",1.45m),
            ]),

            new FundSeed("120841", "quant Mid Cap Fund - Direct Plan Growth", "quant", "Mid Cap",
            [
                ("Reliance Industries","Energy",6.20m),
                ("HDFC Bank Ltd","Financial Services",5.80m),
                ("ICICI Bank Ltd","Financial Services",5.30m),
                ("Hindustan Zinc","Materials",4.50m),
                ("Adani Ports & SEZ","Industrials",4.00m),
                ("Indian Hotels Company","Consumer Services",3.80m),
                ("Power Finance Corp","Financial Services",3.50m),
                ("Bank of Baroda","Financial Services",3.20m),
                ("Jio Financial Services","Financial Services",3.00m),
                ("Samvardhana Motherson International","Consumer Durables",2.80m),
                ("Bharat Electronics Ltd","Industrials",2.50m),
                ("ONGC","Energy",2.30m),
                ("Container Corp of India","Industrials",2.00m),
                ("Steel Authority of India","Materials",1.80m),
                ("Canara Bank","Financial Services",1.60m),
                ("SBI Ltd","Financial Services",1.50m),
                ("Tata Power Company","Utilities",1.40m),
                ("NTPC Ltd","Utilities",1.20m),
                ("RITES Ltd","Industrials",1.10m),
                ("Castrol India","Materials",1.00m),
            ]),

            // ── Popular funds retained for overlap-analysis use ────────────────

            new FundSeed("120503", "HDFC Mid-Cap Opportunities Fund - Regular Growth", "HDFC", "Mid Cap",
            [
                ("Persistent Systems Ltd","Technology",4.82m),
                ("CG Power & Industrial Solutions","Industrials",4.15m),
                ("Tube Investments of India","Industrials",3.74m),
                ("Coforge Ltd","Technology",3.61m),
                ("Bharat Electronics Ltd","Industrials",3.44m),
                ("Max Healthcare Institute","Healthcare",3.32m),
                ("Mphasis Ltd","Technology",3.18m),
                ("Supreme Industries","Materials",2.95m),
                ("Crompton Greaves Consumer Electricals","Consumer Durables",2.88m),
                ("Schaeffler India","Industrials",2.75m),
                ("Sundaram Finance","Financial Services",2.65m),
                ("HDFC Bank Ltd","Financial Services",2.52m),
                ("Bharat Forge","Industrials",2.44m),
                ("Tata Communications","Telecom",2.30m),
                ("Atul Ltd","Materials",2.20m),
                ("Voltas Ltd","Consumer Durables",2.10m),
                ("L&T Finance","Financial Services",2.05m),
                ("Cholamandalam Investment","Financial Services",1.95m),
                ("PNB Housing Finance","Financial Services",1.82m),
                ("Indian Hotels Company","Consumer Services",1.75m),
            ]),
            new FundSeed("120465", "Parag Parikh Flexi Cap Fund - Regular Growth", "PPFAS", "Flexi Cap",
            [
                ("HDFC Bank Ltd","Financial Services",8.44m),
                ("ITC Ltd","Consumer Staples",6.88m),
                ("Alphabet Inc (US)","Technology",5.95m),
                ("Meta Platforms Inc (US)","Technology",5.52m),
                ("Bajaj Holdings","Financial Services",5.12m),
                ("Microsoft Corporation (US)","Technology",4.75m),
                ("Infosys Ltd","Technology",4.45m),
                ("Coal India Ltd","Energy",4.30m),
                ("Motilal Oswal Financial","Financial Services",3.95m),
                ("Amazon.com Inc (US)","Consumer Services",3.60m),
                ("Power Grid Corp of India","Utilities",3.45m),
                ("Persistent Systems Ltd","Technology",3.22m),
                ("ICICI Bank Ltd","Financial Services",3.10m),
                ("HCL Technologies","Technology",2.95m),
                ("Maruti Suzuki India","Consumer Durables",2.80m),
                ("Axis Bank Ltd","Financial Services",2.65m),
                ("Zydus Lifesciences","Healthcare",2.50m),
                ("SBI Life Insurance","Financial Services",2.20m),
                ("Tech Mahindra","Technology",2.10m),
                ("Oracle Financial Services","Technology",1.98m),
            ]),
            new FundSeed("119597", "Axis Bluechip Fund - Regular Growth", "Axis", "Large Cap",
            [
                ("HDFC Bank Ltd","Financial Services",9.85m),
                ("ICICI Bank Ltd","Financial Services",8.72m),
                ("Infosys Ltd","Technology",7.45m),
                ("Reliance Industries","Energy",6.90m),
                ("Axis Bank Ltd","Financial Services",5.80m),
                ("Bajaj Finance Ltd","Financial Services",5.25m),
                ("Maruti Suzuki India","Consumer Durables",4.78m),
                ("Kotak Mahindra Bank","Financial Services",4.52m),
                ("Larsen & Toubro Ltd","Industrials",4.35m),
                ("TCS Ltd","Technology",4.10m),
                ("HCL Technologies","Technology",3.88m),
                ("Titan Company Ltd","Consumer Durables",3.65m),
                ("Asian Paints Ltd","Materials",3.40m),
                ("Hindustan Unilever","Consumer Staples",3.20m),
                ("Wipro Ltd","Technology",2.95m),
                ("Nestle India","Consumer Staples",2.70m),
                ("Bharti Airtel","Telecom",2.55m),
                ("UltraTech Cement","Materials",2.30m),
                ("Tata Motors Ltd","Consumer Durables",2.10m),
                ("Sun Pharmaceutical","Healthcare",1.95m),
            ]),
            new FundSeed("118701", "Mirae Asset Large Cap Fund - Regular Growth", "Mirae Asset", "Large Cap",
            [
                ("HDFC Bank Ltd","Financial Services",9.25m),
                ("ICICI Bank Ltd","Financial Services",7.95m),
                ("Reliance Industries","Energy",7.40m),
                ("Infosys Ltd","Technology",6.85m),
                ("Bharti Airtel","Telecom",5.60m),
                ("Larsen & Toubro Ltd","Industrials",5.10m),
                ("TCS Ltd","Technology",4.80m),
                ("Axis Bank Ltd","Financial Services",4.55m),
                ("Maruti Suzuki India","Consumer Durables",4.20m),
                ("Kotak Mahindra Bank","Financial Services",3.90m),
                ("HCL Technologies","Technology",3.65m),
                ("ITC Ltd","Consumer Staples",3.40m),
                ("Bajaj Finance Ltd","Financial Services",3.15m),
                ("SBI Ltd","Financial Services",2.95m),
                ("Sun Pharmaceutical","Healthcare",2.70m),
                ("Titan Company Ltd","Consumer Durables",2.45m),
                ("Asian Paints Ltd","Materials",2.30m),
                ("Hindustan Unilever","Consumer Staples",2.15m),
                ("NTPC Ltd","Utilities",2.00m),
                ("Tata Steel","Materials",1.85m),
            ]),
            new FundSeed("120716", "ICICI Prudential Bluechip Fund - Regular Growth", "ICICI Prudential", "Large Cap",
            [
                ("HDFC Bank Ltd","Financial Services",8.90m),
                ("ICICI Bank Ltd","Financial Services",8.20m),
                ("Reliance Industries","Energy",7.75m),
                ("Infosys Ltd","Technology",6.50m),
                ("Larsen & Toubro Ltd","Industrials",5.85m),
                ("Bharti Airtel","Telecom",5.30m),
                ("TCS Ltd","Technology",4.65m),
                ("Axis Bank Ltd","Financial Services",4.40m),
                ("Maruti Suzuki India","Consumer Durables",3.95m),
                ("SBI Ltd","Financial Services",3.70m),
                ("Kotak Mahindra Bank","Financial Services",3.45m),
                ("HCL Technologies","Technology",3.20m),
                ("Bajaj Finance Ltd","Financial Services",3.00m),
                ("ITC Ltd","Consumer Staples",2.80m),
                ("NTPC Ltd","Utilities",2.60m),
                ("Sun Pharmaceutical","Healthcare",2.40m),
                ("Hindustan Unilever","Consumer Staples",2.20m),
                ("Titan Company Ltd","Consumer Durables",2.05m),
                ("Asian Paints Ltd","Materials",1.90m),
                ("UltraTech Cement","Materials",1.75m),
            ]),
        };
    }

    private record HoldingEntry(string Stock, string Sector, decimal Weight);

    private class FundSeed
    {
        public string SchemeCode { get; }
        public string SchemeName { get; }
        public string FundHouse { get; }
        public string Category { get; }
        public List<HoldingEntry> Holdings { get; }

        public FundSeed(string code, string name, string house, string category,
            (string stock, string sector, decimal weight)[] holdings)
        {
            SchemeCode = code;
            SchemeName = name;
            FundHouse  = house;
            Category   = category;
            Holdings   = holdings.Select(h => new HoldingEntry(h.stock, h.sector, h.weight)).ToList();
        }
    }
}
