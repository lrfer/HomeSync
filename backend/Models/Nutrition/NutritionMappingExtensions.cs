using System;
using System.Globalization;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Models.Nutrition;

public static class NutritionMappingExtensions
{
    /// <summary>
    /// Padroniza a capitalização do nome do produto (Title Case).
    /// </summary>
    public static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return name ?? string.Empty;
        var textInfo = CultureInfo.InvariantCulture.TextInfo;
        return textInfo.ToTitleCase(name.Trim().ToLowerInvariant());
    }

    public static ProductNutritionDto ToDto(this CommercialProduct product, string source, bool isGeneric)
    {
        return new ProductNutritionDto
        {
            Name = NormalizeName(product.Name),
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

    public static ProductNutritionDto ToDto(this BaseIngredient ingredient, string source, bool isGeneric)
    {
        return new ProductNutritionDto
        {
            Name = NormalizeName(ingredient.Name),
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

    public static ProductNutritionDto ToDto(this GlobalProduct globalProduct, string source, bool isGeneric)
    {
        return new ProductNutritionDto
        {
            Name = NormalizeName(globalProduct.Name),
            Brand = globalProduct.Brand,
            Barcode = globalProduct.Barcode,
            Calories = globalProduct.MacrosPer100.Calories,
            Carbs = globalProduct.MacrosPer100.Carbs,
            Proteins = globalProduct.MacrosPer100.Proteins,
            Fats = globalProduct.MacrosPer100.Fats,
            Fiber = globalProduct.MacrosPer100.Fiber,
            Sodium = globalProduct.MacrosPer100.Sodium,
            Source = source,
            IsGeneric = isGeneric
        };
    }

    public static CommercialProduct ToCommercialProduct(this GlobalProduct globalProduct)
    {
        return new CommercialProduct
        {
            Barcode = globalProduct.Barcode,
            Brand = globalProduct.Brand,
            Name = NormalizeName(globalProduct.Name),
            Calories = globalProduct.MacrosPer100.Calories,
            Carbs = globalProduct.MacrosPer100.Carbs,
            Proteins = globalProduct.MacrosPer100.Proteins,
            Fats = globalProduct.MacrosPer100.Fats,
            Fiber = globalProduct.MacrosPer100.Fiber,
            Sodium = globalProduct.MacrosPer100.Sodium
        };
    }

    public static CommercialProduct ToCommercialProduct(string barcode, string name, string brand, Macros macros)
    {
        return new CommercialProduct
        {
            Barcode = barcode,
            Name = NormalizeName(name),
            Brand = brand,
            Calories = macros.Calories,
            Carbs = macros.Carbs,
            Proteins = macros.Proteins,
            Fats = macros.Fats,
            Fiber = macros.Fiber,
            Sodium = macros.Sodium
        };
    }

    public static GlobalProduct ToGlobalProduct(string barcode, string name, string brand, Macros macros, string profileId)
    {
        return new GlobalProduct
        {
            Id = Guid.NewGuid().ToString(),
            Barcode = barcode,
            Name = NormalizeName(name),
            Brand = brand,
            MacrosPer100 = macros,
            CreatedByProfileId = profileId
        };
    }
}
