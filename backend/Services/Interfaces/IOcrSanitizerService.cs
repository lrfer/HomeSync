using System.Threading.Tasks;

namespace HomeSync.Api.Services;

public class SanitizedOcrItem
{
    public string Name { get; set; } = string.Empty;
    public double Quantity { get; set; } = 1.0;
    public string Unit { get; set; } = "un";
    public decimal? Price { get; set; }
    public bool RequiresManualReview { get; set; }
}

public interface IOcrSanitizerService
{
    Task<SanitizedOcrItem> SanitiseAsync(string rawName, decimal? rawPrice, string? profileId);
}
