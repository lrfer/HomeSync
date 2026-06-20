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
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Services;

public class MacronutrientEngine : IMacronutrientEngine
{
    private readonly IEnumerable<INutritionProvider> _providers;
    private readonly AppDbContext _dbContext;
    private readonly IRepository<GlobalProduct> _globalProductRepo;
    private readonly ILogger<MacronutrientEngine> _logger;

    public MacronutrientEngine(
        IEnumerable<INutritionProvider> providers,
        AppDbContext dbContext,
        IRepository<GlobalProduct> globalProductRepo,
        ILogger<MacronutrientEngine> logger)
    {
        // Garante que os provedores sejam executados na ordem correta (Local -> Global -> OFF -> Genérico)
        _providers = providers.OrderBy(p => p.Order);
        _dbContext = dbContext;
        _globalProductRepo = globalProductRepo;
        _logger = logger;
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

        // Se chegou aqui é porque o GenericFallbackProvider falhou ou não estava registrado
        // Para não quebrar o contrato do DTO, garantimos pelo menos um retorno vazio base
        return new ProductNutritionDto
        {
            Barcode = barcode ?? string.Empty,
            Name = name ?? "Desconhecido",
            Brand = "",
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
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Erro de concorrência ou persistência ao gravar Crowdsourcing para o barcode {Barcode}.", barcode);
            throw; // R11-B1: Propagamos a exceção ao invés de falso-positivo, pois o produto não foi de fato gravado.
        }

        return localProduct;
    }
}

