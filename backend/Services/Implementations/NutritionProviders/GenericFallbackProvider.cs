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
            var words = name.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (var word in words)
            {
                if (word.Length < 3) continue;
                
                var baseIngredient = await _dbContext.BaseIngredients
                    .FirstOrDefaultAsync(i => EF.Functions.ILike(i.Name, $"%{word}%"), cancellationToken);

                if (baseIngredient != null)
                {
                    return new ProductNutritionDto
                    {
                        Name = $"{name} (Estimativa Genérica)",
                        Brand = "Genérico",
                        Barcode = barcode,
                        Calories = baseIngredient.Calories,
                        Carbs = baseIngredient.Carbs,
                        Proteins = baseIngredient.Proteins,
                        Fats = baseIngredient.Fats,
                        Fiber = baseIngredient.Fiber,
                        Sodium = baseIngredient.Sodium,
                        Source = "GenericFallback",
                        IsGeneric = true
                    };
                }
            }
        }

        // Final generic zeroed fallback
        return new ProductNutritionDto
        {
            Name = name ?? "Produto Desconhecido",
            Brand = "Desconhecido",
            Barcode = barcode,
            Calories = 0,
            Carbs = 0,
            Proteins = 0,
            Fats = 0,
            Fiber = 0,
            Sodium = 0,
            Source = "GenericFallback",
            IsGeneric = true
        };
    }
}
