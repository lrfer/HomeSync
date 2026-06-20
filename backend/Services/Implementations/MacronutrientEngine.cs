using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services.NutritionProviders;

namespace HomeSync.Api.Services;

public class MacronutrientEngine : IMacronutrientEngine
{
    private readonly IEnumerable<INutritionProvider> _providers;
    private readonly AppDbContext _dbContext;
    private readonly IRepository<GlobalProduct> _globalProductRepo;

    public MacronutrientEngine(
        IEnumerable<INutritionProvider> providers,
        AppDbContext dbContext,
        IRepository<GlobalProduct> globalProductRepo)
    {
        // Garante que os provedores sejam executados na ordem correta (Local -> Global -> OFF -> Genérico)
        _providers = providers.OrderBy(p => p.Order);
        _dbContext = dbContext;
        _globalProductRepo = globalProductRepo;
    }

    public async Task<ProductNutritionDto> LookupNutritionAsync(string? barcode, string? name, CancellationToken cancellationToken = default)
    {
        foreach (var provider in _providers)
        {
            var result = await provider.TryGetNutritionAsync(barcode, name, cancellationToken);
            if (result != null)
            {
                return result;
            }
        }

        // Final generic zeroed fallback (safety net)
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

    public async Task<CommercialProduct> CrowdsourceProductAsync(string barcode, string name, string brand, Macros macros, string profileId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            throw new ArgumentException("Código de barras é obrigatório para cadastrar um produto global.");
        }

        var existingGlobal = await _globalProductRepo.FindOneAsync(gp => gp.Barcode == barcode);
        if (existingGlobal == null)
        {
            var newGlobal = new GlobalProduct
            {
                Barcode = barcode,
                Name = name,
                Brand = brand,
                MacrosPer100 = macros,
                CreatedByProfileId = profileId
            };
            await _globalProductRepo.CreateAsync(newGlobal);
        }

        // Persiste ou atualiza no catálogo local
        var localProduct = await _dbContext.CommercialProducts
            .FirstOrDefaultAsync(p => p.Barcode == barcode, cancellationToken);

        if (localProduct == null)
        {
            localProduct = new CommercialProduct
            {
                Barcode = barcode,
                Name = name.ToLowerInvariant(),
                Brand = brand,
                Calories = macros.Calories,
                Carbs = macros.Carbs,
                Proteins = macros.Proteins,
                Fats = macros.Fats,
                Fiber = macros.Fiber,
                Sodium = macros.Sodium
            };
            _dbContext.CommercialProducts.Add(localProduct);
        }
        else
        {
            localProduct.Name = name.ToLowerInvariant();
            localProduct.Brand = brand;
            localProduct.Calories = macros.Calories;
            localProduct.Carbs = macros.Carbs;
            localProduct.Proteins = macros.Proteins;
            localProduct.Fats = macros.Fats;
            localProduct.Fiber = macros.Fiber;
            localProduct.Sodium = macros.Sodium;
            _dbContext.CommercialProducts.Update(localProduct);
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Ignorar erro de concorrência se outra thread inseriu simultaneamente
        }

        return localProduct;
    }
}

