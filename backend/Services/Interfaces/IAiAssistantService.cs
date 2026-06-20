using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;

namespace HomeSync.Api.Services;

public interface IAiAssistantService
{
    Task<List<NfceItem>> ParseReceiptOcrAsync(string base64Image, CancellationToken cancellationToken = default);
    Task<PantryOcrResponse> ParseProductOcrAsync(string base64Image, CancellationToken cancellationToken = default);
    Task<NutritionOcrResponse> ParseNutritionOcrAsync(string base64Image, CancellationToken cancellationToken = default);
    Task<MealPlan> GenerateWeeklyMealPlanAsync(List<Recipe> availableRecipes, List<PantryItem> pantryItems, DateTime weekStart, CancellationToken cancellationToken = default);
}
