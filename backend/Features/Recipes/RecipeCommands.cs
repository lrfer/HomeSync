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
        recipe.ProfileId = _userContext.ActiveProfileId;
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
        var recipe = command.Recipe;
        recipe.ProfileId = _userContext.ActiveProfileId;
        recipe.RecalculateMacrosFromIngredients();
        var existing = await _recipeRepository.GetByIdAsync(command.Id, cancellationToken);
        if (existing != null)
        {
            recipe.CreatedAt = existing.CreatedAt;
        }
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
