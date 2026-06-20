using System.Threading.Tasks;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;

using System.Threading;

namespace HomeSync.Api.Services;

public interface IMacronutrientEngine
{
    Task<ProductNutritionDto> LookupNutritionAsync(string? barcode, string? name, CancellationToken cancellationToken = default);
    Task<CommercialProduct> CrowdsourceProductAsync(string barcode, string name, string brand, Macros macros, string profileId, CancellationToken cancellationToken = default);
}
