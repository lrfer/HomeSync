using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.MealPlan.Services;

/// <summary>
/// Persiste (upsert por semana) um <see cref="Models.MealPlan"/> do perfil ativo. Extraído do
/// <c>UpsertMealPlanCommandHandler</c> (R17-B4) para que o <c>GenerateWeeklyMealPlanCommandHandler</c>
/// grave DIRETAMENTE no mesmo escopo/UoW, em vez de despachar <c>UpsertMealPlanCommand</c>
/// pelo <c>MediatorBus</c> (que abriria sub-transação aninhada).
/// </summary>
public interface IMealPlanWriter
{
    Task<Models.MealPlan> UpsertAsync(Models.MealPlan plan, CancellationToken cancellationToken = default);
}

public class MealPlanWriter : IMealPlanWriter
{
    private readonly IRepository<Models.MealPlan> _mealPlanRepository;
    private readonly IUserContext _userContext;

    public MealPlanWriter(IRepository<Models.MealPlan> mealPlanRepository, IUserContext userContext)
    {
        _mealPlanRepository = mealPlanRepository;
        _userContext = userContext;
    }

    public async Task<Models.MealPlan> UpsertAsync(Models.MealPlan plan, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        plan.ProfileId = profileId;
        plan.WeekStartDate = DateTime.SpecifyKind(plan.WeekStartDate.Date, DateTimeKind.Utc);
        var start = plan.WeekStartDate;
        var end = DateTime.SpecifyKind(start.AddDays(7), DateTimeKind.Utc);

        var existing = await _mealPlanRepository.FindOneAsync(m =>
            m.WeekStartDate >= start &&
            m.WeekStartDate < end &&
            (string.IsNullOrEmpty(profileId) || m.ProfileId == profileId));

        if (existing != null)
        {
            plan.Id = existing.Id;
            plan.CreatedAt = existing.CreatedAt;
            _mealPlanRepository.Update(existing.Id!, plan);
        }
        else
        {
            plan.CreatedAt = DateTime.UtcNow;
            await _mealPlanRepository.CreateAsync(plan);
        }
        return plan;
    }
}
