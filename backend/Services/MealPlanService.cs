using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using MongoDB.Driver;

namespace HomeSync.Api.Services;

/// <summary>
/// Serviço CRUD para o planejador semanal de refeições.
/// </summary>
public class MealPlanService : IMealPlanService
{
    private readonly IRepository<MealPlan> _mealPlanRepository;
    private readonly IUserContext _userContext;

    public MealPlanService(IRepository<MealPlan> mealPlanRepository, IUserContext userContext)
    {
        _mealPlanRepository = mealPlanRepository;
        _userContext = userContext;
    }

    public async Task<MealPlan?> GetByWeekAsync(DateTime weekStart)
    {
        var profileId = _userContext.ActiveProfileId;
        var start = weekStart.Date;
        var end = start.AddDays(7);
        var dateFilter = Builders<MealPlan>.Filter.Gte(m => m.WeekStartDate, start)
            & Builders<MealPlan>.Filter.Lt(m => m.WeekStartDate, end);
        var filter = !string.IsNullOrEmpty(profileId)
            ? dateFilter & Builders<MealPlan>.Filter.Eq(m => m.ProfileId, profileId)
            : dateFilter;
        return await _mealPlanRepository.FindOneAsync(filter);
    }

    public async Task<MealPlan> UpsertAsync(MealPlan plan)
    {
        var profileId = _userContext.ActiveProfileId;
        plan.ProfileId = profileId;
        var start = plan.WeekStartDate.Date;
        var end = start.AddDays(7);
        var filter = Builders<MealPlan>.Filter.Gte(m => m.WeekStartDate, start)
            & Builders<MealPlan>.Filter.Lt(m => m.WeekStartDate, end);

        if (!string.IsNullOrEmpty(profileId))
            filter &= Builders<MealPlan>.Filter.Eq(m => m.ProfileId, profileId);

        var existing = await _mealPlanRepository.FindOneAsync(filter);
        if (existing != null)
        {
            plan.Id = existing.Id;
            await _mealPlanRepository.UpdateAsync(existing.Id!, plan);
        }
        else
        {
            plan.CreatedAt = DateTime.UtcNow;
            await _mealPlanRepository.CreateAsync(plan);
        }
        return plan;
    }

    public async Task DeleteAsync(string id) =>
        await _mealPlanRepository.DeleteAsync(id);
}
