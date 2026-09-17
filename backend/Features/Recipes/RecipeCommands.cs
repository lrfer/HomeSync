using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Recipes;

// --- Commands ---

public record CreateRecipeCommand(Recipe Recipe) : ICommand<Recipe>;

public record UpdateRecipeCommand(string Id, Recipe Recipe) : ICommand;

public record DeleteRecipeCommand(string Id) : ICommand;

// --- Handlers ---

public class CreateRecipeCommandHandler : ICommandHandler<CreateRecipeCommand, Recipe>
{
    private readonly IRecipeRepository _recipeRepository;
    private readonly IUserContext _userContext;

    public CreateRecipeCommandHandler(IRecipeRepository recipeRepository, IUserContext userContext)
    {
        _recipeRepository = recipeRepository;
        _userContext = userContext;
    }

    public async Task<Recipe> HandleAsync(CreateRecipeCommand command, CancellationToken cancellationToken = default)
    {
        var recipe = command.Recipe;
        recipe.ProfileId = _userContext.GetRequiredActiveProfileId();
        recipe.CreatedByUserId = _userContext.UserId;
        recipe.RecalculateMacrosFromIngredients();
        await _recipeRepository.CreateAsync(recipe);
        return recipe;
    }
}

public class UpdateRecipeCommandHandler : ICommandHandler<UpdateRecipeCommand>
{
    private readonly IRecipeRepository _recipeRepository;
    private readonly IUserContext _userContext;

    public UpdateRecipeCommandHandler(IRecipeRepository recipeRepository, IUserContext userContext)
    {
        _recipeRepository = recipeRepository;
        _userContext = userContext;
    }

    public async Task HandleAsync(UpdateRecipeCommand command, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.GetRequiredActiveProfileId();
        var existing = await _recipeRepository.GetByIdAsync(command.Id, cancellationToken);

        // R22-B5: checagem de dono no domínio, não só no controller.
        if (existing == null)
        {
            throw new Exceptions.NotFoundException("error.recipeNotFound");
        }
        if (existing.ProfileId != profileId)
        {
            throw new Exceptions.ForbiddenException("error.accessDeniedNotYourProfile");
        }

        var recipe = command.Recipe;
        recipe.ProfileId = profileId;
        // Autoria é de quem CRIOU: editar não transfere. O DTO não carrega CreatedByUserId, então
        // sem isto o Map traria null e a receita perderia o autor a cada edição.
        recipe.CreatedByUserId = existing.CreatedByUserId;
        recipe.CreatedAt = existing.CreatedAt;
        recipe.RecalculateMacrosFromIngredients();
        _recipeRepository.Update(command.Id, recipe);
    }
}

public class DeleteRecipeCommandHandler : ICommandHandler<DeleteRecipeCommand>
{
    private readonly IRecipeRepository _recipeRepository;

    public DeleteRecipeCommandHandler(IRecipeRepository recipeRepository)
    {
        _recipeRepository = recipeRepository;
    }

    public async Task HandleAsync(DeleteRecipeCommand command, CancellationToken cancellationToken = default)
    {
        await _recipeRepository.DeleteAsync(command.Id);
    }
}
