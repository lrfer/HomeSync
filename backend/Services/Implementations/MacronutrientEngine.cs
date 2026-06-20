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
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Services.NutritionProviders;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Services;

public class MacronutrientEngine : IMacronutrientEngine
{
    private readonly IEnumerable<INutritionProvider> _providers;
    private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
    private readonly ILogger<MacronutrientEngine> _logger;

    public MacronutrientEngine(
        IEnumerable<INutritionProvider> providers,
        IDbContextFactory<AppDbContext> dbContextFactory,
        ILogger<MacronutrientEngine> logger)
    {
        // Garante que os provedores sejam executados na ordem correta (Local -> Global -> OFF -> Genérico)
        _providers = providers.OrderBy(p => p.Order);
        _dbContextFactory = dbContextFactory;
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

        using var ephemeralContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var existingGlobal = await ephemeralContext.Set<GlobalProduct>().FirstOrDefaultAsync(gp => gp.Barcode == barcode, cancellationToken);
        if (existingGlobal == null)
        {
            var newGlobal = NutritionMappingExtensions.ToGlobalProduct(barcode, name, brand, macros, profileId);
            ephemeralContext.Set<GlobalProduct>().Add(newGlobal);
        }

        // Persiste ou atualiza no catálogo local
        var localProduct = await ephemeralContext.CommercialProducts
            .FirstOrDefaultAsync(p => p.Barcode == barcode, cancellationToken);

        if (localProduct == null)
        {
            localProduct = NutritionMappingExtensions.ToCommercialProduct(barcode, name, brand, macros);
            ephemeralContext.CommercialProducts.Add(localProduct);

            try
            {
                await ephemeralContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Erro de concorrência ou persistência ao gravar Crowdsourcing para o barcode {Barcode}.", barcode);
                throw; // R11-B1: Propagamos a exceção ao invés de falso-positivo, pois o produto não foi de fato gravado.
            }
        }
        else
        {
            if (existingGlobal == null)
            {
                try
                {
                    await ephemeralContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    _logger.LogError(ex, "Erro ao gravar produto global para o barcode {Barcode}.", barcode);
                    throw;
                }
            }
            // Decisão R11-S5 (Opção A): só create — manter o 1º cadastro, ignorar updates de barcode existente.
            // É mais simples e seguro para evitar sobrescrita indevida cross-família.
            _logger.LogInformation("Produto {Barcode} já existe no catálogo local. Ignorando sobrescrita (política 'apenas criação').", barcode);
        }

        return localProduct;
    }
}

