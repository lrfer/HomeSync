using System.Threading.Tasks;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Sqlite;

namespace HomeSync.Api.Services;

public interface IMacronutrientEngine
{
    Task<ProductNutritionDto> LookupNutritionAsync(string? barcode, string? name);
    Task<ProdutoComercial> CrowdsourceProductAsync(string barcode, string name, string brand, Macros macros, string profileId);
}
