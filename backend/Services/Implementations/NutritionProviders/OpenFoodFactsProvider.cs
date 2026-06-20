using System;
using System.Net.Http;
using System.Text.Json;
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

public class OpenFoodFactsProvider : INutritionProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
    private readonly ILogger<OpenFoodFactsProvider> _logger;

    public OpenFoodFactsProvider(
        IHttpClientFactory httpClientFactory,
        IDbContextFactory<AppDbContext> dbContextFactory,
        ILogger<OpenFoodFactsProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _dbContextFactory = dbContextFactory;
        _logger = logger;
    }

    public int Order => 30;

    public async Task<ProductNutritionDto?> TryGetNutritionAsync(string? barcode, string? name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return null;
        }

        try
        {
            // O barcode deve conter apenas números
            if (!System.Text.RegularExpressions.Regex.IsMatch(barcode, @"^\d{8,14}$"))
            {
                return null;
            }

            var client = _httpClientFactory.CreateClient("OpenFoodFacts");
            var url = $"https://world.openfoodfacts.org/api/v0/product/{barcode}.json";
            
            var response = await client.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(json);
            
            if (!doc.RootElement.TryGetProperty("status", out var statusProp) || statusProp.GetInt32() != 1)
            {
                return null;
            }

            if (!doc.RootElement.TryGetProperty("product", out var productProp))
            {
                return null;
            }

            var productName = productProp.TryGetProperty("product_name", out var nameProp) ? nameProp.GetString() : "Produto Importado";
            var brand = productProp.TryGetProperty("brands", out var brandProp) ? brandProp.GetString() : "Desconhecido";

            double calories = 0, carbs = 0, protein = 0, fat = 0, fiber = 0, sodium = 0;

            if (productProp.TryGetProperty("nutriments", out var nutrimentsProp))
            {
                if (nutrimentsProp.TryGetProperty("energy-kcal_100g", out var kcalProp))
                    kcalProp.TryGetDouble(out calories);
                if (nutrimentsProp.TryGetProperty("carbohydrates_100g", out var carbsProp))
                    carbsProp.TryGetDouble(out carbs);
                if (nutrimentsProp.TryGetProperty("proteins_100g", out var protProp))
                    protProp.TryGetDouble(out protein);
                if (nutrimentsProp.TryGetProperty("fat_100g", out var fatProp))
                    fatProp.TryGetDouble(out fat);
                if (nutrimentsProp.TryGetProperty("fiber_100g", out var fiberProp))
                    fiberProp.TryGetDouble(out fiber);
                if (nutrimentsProp.TryGetProperty("sodium_100g", out var sodProp))
                {
                    sodProp.TryGetDouble(out sodium);
                    sodium *= 1000; // converter de g para mg
                }
            }

            var macros = new Macros
            {
                Calories = calories,
                Carbs = carbs,
                Proteins = protein,
                Fats = fat,
                Fiber = fiber,
                Sodium = sodium
            };

            var offProduct = NutritionMappingExtensions.ToCommercialProduct(barcode, productName ?? "Produto Importado", brand ?? "Desconhecido", macros);

            // Cache it in local catalog
            try
            {
                using var ephemeralContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
                ephemeralContext.CommercialProducts.Add(offProduct);
                await ephemeralContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(ex, "Erro de concorrência ao cachear produto OpenFoodFacts {Barcode}. Ignorando o erro.", barcode);
            }

            return offProduct.ToDto(NutritionSources.OpenFoodFacts, false);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Falha de requisição ou buffer estourado (MaxResponseContentBufferSize) ao buscar código {Barcode}", barcode);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao buscar dados do Open Food Facts para o código {Barcode}", barcode);
            return null;
        }
    }
}
