using HomeSync.Api.Models;
using HomeSync.Api.DTOs.Responses;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HomeSync.Api.Services;

public interface IMealPlanService
{
    Task<MealPlan?> GetByWeekAsync(DateTime weekStart);
    Task<MealPlan> UpsertAsync(MealPlan plan);
    Task DeleteAsync(string id);
    Task<MealPlan> GenerateAiPlanAsync(DateTime weekStart);
    Task<List<ShoppingListPredictionDto>> GenerateShoppingListAsync(DateTime weekStart);
}
