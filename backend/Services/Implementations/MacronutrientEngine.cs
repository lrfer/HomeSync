using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Sqlite;
using HomeSync.Api.Repositories;
using HomeSync.Api.Repositories.Sqlite;

namespace HomeSync.Api.Services;

public class MacronutrientEngine : IMacronutrientEngine
{
    private readonly AppDbContext _sqliteContext;
    private readonly IRepository<GlobalProduct> _globalProductRepo;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<MacronutrientEngine> _logger;

    public MacronutrientEngine(
        AppDbContext sqliteContext,
        IRepository<GlobalProduct> globalProductRepo,
        IHttpClientFactory httpClientFactory,
        ILogger<MacronutrientEngine> logger)
    {
        _sqliteContext = sqliteContext;
        _globalProductRepo = globalProductRepo;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<ProductNutritionDto> LookupNutritionAsync(string? barcode, string? name)
    {
        // 1. Search in Local SQLite Database
        if (!string.IsNullOrWhiteSpace(barcode))
        {
            var localProduct = await _sqliteContext.ProdutosComerciais
                .Include(p => p.IngredienteBase)
                .FirstOrDefaultAsync(p => p.Barcode == barcode);

            if (localProduct != null)
            {
                return MapToDto(localProduct, "LocalSqlite", false);
            }
        }

        // Search by name in Local SQLite (if name is provided)
        if (!string.IsNullOrWhiteSpace(name))
        {
            var normalizedName = name.Trim().ToLowerInvariant();
            
            // Try exact/partial match in commercial products
            var localProductByName = await _sqliteContext.ProdutosComerciais
                .Include(p => p.IngredienteBase)
                .FirstOrDefaultAsync(p => p.Name.Contains(normalizedName) || normalizedName.Contains(p.Name));

            if (localProductByName != null)
            {
                return MapToDto(localProductByName, "LocalSqlite", false);
            }

            // Try exact/partial match in base ingredients
            var baseIngredient = await _sqliteContext.IngredientesBases
                .FirstOrDefaultAsync(i => i.Name.Contains(normalizedName) || normalizedName.Contains(i.Name));

            if (baseIngredient != null)
            {
                return MapToDto(baseIngredient, "LocalSqlite", false);
            }
        }

        // 2. Search in Global MongoDB Database (if barcode is present)
        if (!string.IsNullOrWhiteSpace(barcode))
        {
            try
            {
                var globalProduct = await _globalProductRepo.FindOneAsync(gp => gp.Barcode == barcode);
                if (globalProduct != null)
                {
                    // Cache it in SQLite
                    var cachedProduct = new ProdutoComercial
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

                    _sqliteContext.ProdutosComerciais.Add(cachedProduct);
                    await _sqliteContext.SaveChangesAsync();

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
                        Source = "GlobalMongo",
                        IsGeneric = false
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao consultar produto global no MongoDB.");
            }
        }

        // 3. Search in Open Food Facts API (if barcode is present)
        if (!string.IsNullOrWhiteSpace(barcode))
        {
            var offProduct = await FetchFromOpenFoodFactsAsync(barcode);
            if (offProduct != null)
            {
                // Cache it in SQLite
                _sqliteContext.ProdutosComerciais.Add(offProduct);
                await _sqliteContext.SaveChangesAsync();

                return MapToDto(offProduct, "OpenFoodFacts", false);
            }
        }

        // 4. Fallback to similar generic ingredient if name is provided
        if (!string.IsNullOrWhiteSpace(name))
        {
            var words = name.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (var word in words)
            {
                if (word.Length < 3) continue;
                var baseIngredient = await _sqliteContext.IngredientesBases
                    .FirstOrDefaultAsync(i => i.Name.Contains(word));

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

    public async Task<ProdutoComercial> CrowdsourceProductAsync(string barcode, string name, string brand, Macros macros, string profileId)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            throw new ArgumentException("Código de barras é obrigatório para cadastrar um produto global.");
        }

        // Check if already exists in global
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

        // Cache or update in local SQLite
        var localProduct = await _sqliteContext.ProdutosComerciais
            .FirstOrDefaultAsync(p => p.Barcode == barcode);

        if (localProduct == null)
        {
            localProduct = new ProdutoComercial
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
            _sqliteContext.ProdutosComerciais.Add(localProduct);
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
            _sqliteContext.ProdutosComerciais.Update(localProduct);
        }

        await _sqliteContext.SaveChangesAsync();
        return localProduct;
    }

    private async Task<ProdutoComercial?> FetchFromOpenFoodFactsAsync(string barcode)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Add("User-Agent", "HomeSyncApp/1.0 (Luiz@HomeSync.com)");
            var url = $"https://world.openfoodfacts.org/api/v0/product/{barcode}.json";
            
            var response = await client.GetAsync(url);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync();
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
                // Open Food Facts nutritional properties are double/int and can be represented differently
                if (nutrimentsProp.TryGetProperty("energy-kcal_100g", out var kcalProp))
                {
                    kcalProp.TryGetDouble(out calories);
                }
                if (nutrimentsProp.TryGetProperty("carbohydrates_100g", out var carbsProp))
                {
                    carbsProp.TryGetDouble(out carbs);
                }
                if (nutrimentsProp.TryGetProperty("proteins_100g", out var protProp))
                {
                    protProp.TryGetDouble(out protein);
                }
                if (nutrimentsProp.TryGetProperty("fat_100g", out var fatProp))
                {
                    fatProp.TryGetDouble(out fat);
                }
                if (nutrimentsProp.TryGetProperty("fiber_100g", out var fiberProp))
                {
                    fiberProp.TryGetDouble(out fiber);
                }
                if (nutrimentsProp.TryGetProperty("sodium_100g", out var sodProp))
                {
                    sodProp.TryGetDouble(out sodium);
                    sodium *= 1000; // convert g to mg
                }
            }

            return new ProdutoComercial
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
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao buscar dados do Open Food Facts para o código {Barcode}", barcode);
            return null;
        }
    }

    private ProductNutritionDto MapToDto(ProdutoComercial product, string source, bool isGeneric)
    {
        return new ProductNutritionDto
        {
            Name = product.Name,
            Brand = product.Brand,
            Barcode = product.Barcode,
            Calories = product.Calories,
            Carbs = product.Carbs,
            Proteins = product.Proteins,
            Fats = product.Fats,
            Fiber = product.Fiber,
            Sodium = product.Sodium,
            Source = source,
            IsGeneric = isGeneric
        };
    }

    private ProductNutritionDto MapToDto(IngredienteBase ingredient, string source, bool isGeneric)
    {
        return new ProductNutritionDto
        {
            Name = ingredient.Name,
            Brand = "Genérico",
            Barcode = null,
            Calories = ingredient.Calories,
            Carbs = ingredient.Carbs,
            Proteins = ingredient.Proteins,
            Fats = ingredient.Fats,
            Fiber = ingredient.Fiber,
            Sodium = ingredient.Sodium,
            Source = source,
            IsGeneric = isGeneric
        };
    }
}
