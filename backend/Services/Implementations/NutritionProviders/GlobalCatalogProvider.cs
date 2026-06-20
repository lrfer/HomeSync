using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Services.NutritionProviders;

public class GlobalCatalogProvider : INutritionProvider
{
    private readonly IRepository<GlobalProduct> _globalProductRepo;
    private readonly AppDbContext _dbContext;
    private readonly ILogger<GlobalCatalogProvider> _logger;

    public GlobalCatalogProvider(
        IRepository<GlobalProduct> globalProductRepo,
        AppDbContext dbContext,
        ILogger<GlobalCatalogProvider> logger)
    {
        _globalProductRepo = globalProductRepo;
        _dbContext = dbContext;
        _logger = logger;
    }

    public int Order => 20;

    public async Task<ProductNutritionDto?> TryGetNutritionAsync(string? barcode, string? name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return null;
        }

        try
        {
            var globalProduct = await _globalProductRepo.FindOneAsync(gp => gp.Barcode == barcode);
            if (globalProduct != null)
            {
                // Persiste no catálogo local
                try
                {
                    var cachedProduct = new CommercialProduct
                    {
                        Barcode = globalProduct.Barcode,
                        Brand = globalProduct.Brand,
                        Name = globalProduct.Name.ToLowerInvariant(),
                        Calories = globalProduct.MacrosPer100.Calories,
                        Carbs = globalProduct.MacrosPer100.Carbs,
                        Proteins = globalProduct.MacrosPer100.Proteins,
                        Fats = globalProduct.MacrosPer100.Fats,
                        Fiber = globalProduct.MacrosPer100.Fiber,
                        Sodium = globalProduct.MacrosPer100.Sodium
                    };

                    _dbContext.CommercialProducts.Add(cachedProduct);
                    await _dbContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    // Concorrência ao tentar gravar o cache - degrada graciosamente
                    _logger.LogWarning(ex, "Erro de concorrência ao cachear produto global {Barcode}. Ignorando o erro.", barcode);
                }

                return new ProductNutritionDto
                {
                    Name = globalProduct.Name,
                    Brand = globalProduct.Brand,
                    Barcode = globalProduct.Barcode,
                    Calories = globalProduct.MacrosPer100.Calories,
                    Carbs = globalProduct.MacrosPer100.Carbs,
                    Proteins = globalProduct.MacrosPer100.Proteins,
                    Fats = globalProduct.MacrosPer100.Fats,
                    Fiber = globalProduct.MacrosPer100.Fiber,
                    Sodium = globalProduct.MacrosPer100.Sodium,
                    Source = "GlobalPostgres",
                    IsGeneric = false
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao consultar produto global no PostgreSQL.");
        }

        return null;
    }
}
