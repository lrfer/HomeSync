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

namespace HomeSync.Api.Services.NutritionProviders;

public class OpenFoodFactsProvider : INutritionProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly AppDbContext _dbContext;
    private readonly ILogger<OpenFoodFactsProvider> _logger;

    public OpenFoodFactsProvider(
        IHttpClientFactory httpClientFactory,
        AppDbContext dbContext,
        ILogger<OpenFoodFactsProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _dbContext = dbContext;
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
            // O barcode deve conter apenas números ou ser encodado
            if (!System.Text.RegularExpressions.Regex.IsMatch(barcode, @"^\d{8,14}$"))
            {
                barcode = Uri.EscapeDataString(barcode);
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

            var offProduct = new CommercialProduct
            {
                Barcode = barcode,
                Brand = brand ?? "Desconhecido",
                Name = (productName ?? "Produto Importado").ToLowerInvariant(),
                Calories = calories,
                Carbs = carbs,
                Proteins = protein,
                Fats = fat,
                Fiber = fiber,
                Sodium = sodium
            };

            // Cache it in local catalog
            try
            {
                _dbContext.CommercialProducts.Add(offProduct);
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(ex, "Erro de concorrência ao cachear produto OpenFoodFacts {Barcode}. Ignorando o erro.", barcode);
            }

            return new ProductNutritionDto
            {
                Name = offProduct.Name,
                Brand = offProduct.Brand,
                Barcode = offProduct.Barcode,
                Calories = offProduct.Calories,
                Carbs = offProduct.Carbs,
                Proteins = offProduct.Proteins,
                Fats = offProduct.Fats,
                Fiber = offProduct.Fiber,
                Sodium = offProduct.Sodium,
                Source = "OpenFoodFacts",
                IsGeneric = false
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao buscar dados do Open Food Facts para o código {Barcode}", barcode);
            return null;
        }
    }
}
