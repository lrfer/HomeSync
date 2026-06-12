using HomeSync.Api.Models;
using System;
using System.Threading.Tasks;

namespace HomeSync.Api.Services;

public interface IMealPlanService
{
    Task<MealPlan?> GetByWeekAsync(DateTime weekStart);
    Task<MealPlan> UpsertAsync(MealPlan plan);
    Task DeleteAsync(string id);
}
