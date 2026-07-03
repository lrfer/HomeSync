using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Services.NutritionProviders;

public class GenericFallbackProvider : INutritionProvider
{
    private readonly AppDbContext _dbContext;

    public GenericFallbackProvider(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public int Order => 40;

    public async Task<ProductNutritionDto?> TryGetNutritionAsync(string? barcode, string? name, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            var words = name.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length >= 3)
                .ToList();

            if (words.Any())
            {
            var isInMemory = _dbContext.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory";
            
            BaseIngredient? baseIngredient;
            if (isInMemory)
            {
                baseIngredient = await _dbContext.BaseIngredients
                    .AsAsyncEnumerable()
                    .FirstOrDefaultAsync(i => words.Any(w => i.Name.ToLower().Contains(w)), cancellationToken);
            }
            else
            {
                baseIngredient = await _dbContext.BaseIngredients
                    .FirstOrDefaultAsync(i => words.Any(w => EF.Functions.ILike(i.Name, $"%{w}%")), cancellationToken);
            }

                if (baseIngredient != null)
                {
                    var dto = baseIngredient.ToDto(NutritionSources.GenericFallback, true);
                    // Adicionar sufixo informativo
                    dto.Name = $"{dto.Name} (Estimativa Genérica)";
                    dto.Barcode = barcode;
                    return dto;
                }
            }
        }

        // Final generic zeroed fallback
        var fallbackDto = NutritionMappingExtensions.ToCommercialProduct(barcode ?? string.Empty, name ?? "Produto Desconhecido", "Desconhecido", new Macros())
            .ToDto(NutritionSources.GenericFallback, true);
        
        return fallbackDto;
    }
}
