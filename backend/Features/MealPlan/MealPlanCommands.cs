using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.MealPlan;

// --- Commands ---

public record UpsertMealPlanCommand(Models.MealPlan Plan) : ICommand<Models.MealPlan>;

public record DeleteMealPlanCommand(string Id) : ICommand;

public record GenerateWeeklyMealPlanCommand(DateTime WeekStart) : ICommand<Models.MealPlan>;

// --- Handlers ---

public class UpsertMealPlanCommandHandler : ICommandHandler<UpsertMealPlanCommand, Models.MealPlan>
{
    private readonly IRepository<Models.MealPlan> _mealPlanRepository;
    private readonly IUserContext _userContext;

    public UpsertMealPlanCommandHandler(IRepository<Models.MealPlan> mealPlanRepository, IUserContext userContext)
    {
        _mealPlanRepository = mealPlanRepository;
        _userContext = userContext;
    }

    public async Task<Models.MealPlan> HandleAsync(UpsertMealPlanCommand command, CancellationToken cancellationToken = default)
    {
        var plan = command.Plan;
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
            await _mealPlanRepository.UpdateAsync(existing.Id!, plan);
        }
        else
        {
            plan.CreatedAt = DateTime.UtcNow;
            await _mealPlanRepository.CreateAsync(plan);
        }
        return plan;
    }
}

public class DeleteMealPlanCommandHandler : ICommandHandler<DeleteMealPlanCommand>
{
    private readonly IRepository<Models.MealPlan> _mealPlanRepository;
    private readonly IUserContext _userContext;

    public DeleteMealPlanCommandHandler(IRepository<Models.MealPlan> mealPlanRepository, IUserContext userContext)
    {
        _mealPlanRepository = mealPlanRepository;
        _userContext = userContext;
    }

    public async Task HandleAsync(DeleteMealPlanCommand command, CancellationToken cancellationToken = default)
    {
        var plan = await _mealPlanRepository.GetByIdAsync(command.Id, cancellationToken);
        if (plan == null) return; // idempotente

        // R17-S3: só exclui plano do perfil ativo do chamador (fecha IDOR de escrita entre perfis).
        // Fail-closed: guard a favor do DONO do registro. Plano SEM ProfileId é legado (excluível);
        // plano COM dono exige match — chamador sem ActiveProfileId (nunca ocorre autenticado) é negado.
        var profileId = _userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(plan.ProfileId) && plan.ProfileId != profileId)
        {
            throw new Exceptions.ForbiddenException("error.accessDeniedNotYourProfile");
        }

        await _mealPlanRepository.DeleteAsync(command.Id, cancellationToken);
    }
}

public class GenerateWeeklyMealPlanCommandHandler : ICommandHandler<GenerateWeeklyMealPlanCommand, Models.MealPlan>
{
    private readonly IMediatorBus _mediator;
    private readonly IAiAssistantService _iaService;

    public GenerateWeeklyMealPlanCommandHandler(
        IMediatorBus mediator,
        IAiAssistantService iaService)
    {
        _mediator = mediator;
        _iaService = iaService;
    }

    public async Task<Models.MealPlan> HandleAsync(GenerateWeeklyMealPlanCommand command, CancellationToken cancellationToken = default)
    {
        var recipesResult = await _mediator.QueryAsync(new Recipes.GetAllRecipesQuery(), cancellationToken);
        var pantry = await _mediator.QueryAsync(new Pantry.GetPantryItemsQuery(), cancellationToken);
        var generatedPlan = await _iaService.GenerateWeeklyMealPlanAsync(recipesResult.Items, pantry, command.WeekStart);
        return await _mediator.SendAsync(new UpsertMealPlanCommand(generatedPlan));
    }
}
