using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Services.NutritionProviders;

public class LocalCatalogProvider : INutritionProvider
{
    private readonly AppDbContext _dbContext;

    public LocalCatalogProvider(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public int Order => 10;

    public async Task<ProductNutritionDto?> TryGetNutritionAsync(string? barcode, string? name, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(barcode))
        {
            var localProduct = await _dbContext.CommercialProducts
                .Include(p => p.BaseIngredient)
                .FirstOrDefaultAsync(p => p.Barcode == barcode, cancellationToken);

            if (localProduct != null)
            {
                return MapToDto(localProduct, "LocalCatalog", false);
            }
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            var normalizedName = name.Trim().ToLowerInvariant();

            var localProductByName = await _dbContext.CommercialProducts
                .Include(p => p.BaseIngredient)
                .FirstOrDefaultAsync(p => EF.Functions.ILike(p.Name, $"%{normalizedName}%"), cancellationToken);

            if (localProductByName != null)
            {
                return MapToDto(localProductByName, "LocalCatalog", false);
            }

            var baseIngredient = await _dbContext.BaseIngredients
                .FirstOrDefaultAsync(i => EF.Functions.ILike(i.Name, $"%{normalizedName}%"), cancellationToken);

            if (baseIngredient != null)
            {
                return MapToDto(baseIngredient, "LocalCatalog", false);
            }
        }

        return null;
    }

    private ProductNutritionDto MapToDto(CommercialProduct product, string source, bool isGeneric)
    {
        return new ProductNutritionDto
        {
            Name = product.Name,
            Brand = product.Brand,
            Barcode = product.Barcode,
            Calories = product.Calories,
            Carbs = product.Carbs,
            Proteins = product.Proteins,
            Fats = product.Fats,
            Fiber = product.Fiber,
            Sodium = product.Sodium,
            Source = source,
            IsGeneric = isGeneric
        };
    }

    private ProductNutritionDto MapToDto(BaseIngredient ingredient, string source, bool isGeneric)
    {
        return new ProductNutritionDto
        {
            Name = ingredient.Name,
            Brand = "Genérico",
            Barcode = null,
            Calories = ingredient.Calories,
            Carbs = ingredient.Carbs,
            Proteins = ingredient.Proteins,
            Fats = ingredient.Fats,
            Fiber = ingredient.Fiber,
            Sodium = ingredient.Sodium,
            Source = source,
            IsGeneric = isGeneric
        };
    }
}
