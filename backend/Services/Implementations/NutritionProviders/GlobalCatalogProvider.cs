using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;
using HomeSync.Api.Repositories;
using HomeSync.Api.Architecture.CQRS;

namespace HomeSync.Api.Services.NutritionProviders;

public class GlobalCatalogProvider : INutritionProvider
{
    private readonly IRepository<GlobalProduct> _globalProductRepo;
    private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
    private readonly ILogger<GlobalCatalogProvider> _logger;

    public GlobalCatalogProvider(
        IRepository<GlobalProduct> globalProductRepo,
        IDbContextFactory<AppDbContext> dbContextFactory,
        ILogger<GlobalCatalogProvider> logger)
    {
        _globalProductRepo = globalProductRepo;
        _dbContextFactory = dbContextFactory;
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
                    var cachedProduct = globalProduct.ToCommercialProduct();

                    using var ephemeralContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
                    ephemeralContext.CommercialProducts.Add(cachedProduct);
                    await ephemeralContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    // Concorrência ao tentar gravar o cache - degrada graciosamente
                    _logger.LogWarning(ex, "Erro de concorrência ao cachear produto global {Barcode}. Ignorando o erro.", barcode);
                }

                return globalProduct.ToDto(NutritionSources.GlobalPostgres, false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao consultar produto global no {Source}.", NutritionSources.GlobalPostgres);
        }

        return null;
    }
}
