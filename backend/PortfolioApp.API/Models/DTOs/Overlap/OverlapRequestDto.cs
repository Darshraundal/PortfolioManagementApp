using System.ComponentModel.DataAnnotations;

namespace PortfolioApp.API.Models.DTOs.Overlap;

public class OverlapRequestDto
{
    [Required]
    [MinLength(2, ErrorMessage = "At least 2 scheme codes required.")]
    public List<string> SchemeCodes { get; set; } = new();
}
