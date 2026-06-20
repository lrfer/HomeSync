using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Services.NutritionProviders;

public interface INutritionProvider
{
    int Order { get; }
    Task<ProductNutritionDto?> TryGetNutritionAsync(string? barcode, string? name, CancellationToken cancellationToken = default);
}
