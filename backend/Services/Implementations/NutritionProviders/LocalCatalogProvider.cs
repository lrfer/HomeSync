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
                return localProduct.ToDto(NutritionSources.LocalCatalog, false);
            }
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            var normalizedName = name.Trim().ToLowerInvariant();

            var isInMemory = _dbContext.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory";

            CommercialProduct? localProductByName;
            if (isInMemory)
            {
                localProductByName = await _dbContext.CommercialProducts
                    .Include(p => p.BaseIngredient)
                    .AsAsyncEnumerable()
                    .FirstOrDefaultAsync(p => p.Name.ToLower().Contains(normalizedName), cancellationToken);
            }
            else
            {
                localProductByName = await _dbContext.CommercialProducts
                    .Include(p => p.BaseIngredient)
                    .FirstOrDefaultAsync(p => EF.Functions.ILike(p.Name, $"%{normalizedName}%"), cancellationToken);
            }

            if (localProductByName != null)
            {
                return localProductByName.ToDto(NutritionSources.LocalCatalog, false);
            }

            BaseIngredient? baseIngredient;
            if (isInMemory)
            {
                baseIngredient = await _dbContext.BaseIngredients
                    .AsAsyncEnumerable()
                    .FirstOrDefaultAsync(i => i.Name.ToLower().Contains(normalizedName), cancellationToken);
            }
            else
            {
                baseIngredient = await _dbContext.BaseIngredients
                    .FirstOrDefaultAsync(i => EF.Functions.ILike(i.Name, $"%{normalizedName}%"), cancellationToken);
            }

            if (baseIngredient != null)
            {
                return baseIngredient.ToDto(NutritionSources.LocalCatalog, true);
            }
        }

        return null;
    }

}
