using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Services;

namespace HomeSync.Api.Commands;

public class CookRecipeCommandHandler : ICommandHandler<CookRecipeCommand, List<string>>
{
    private readonly IRecipeService _recipeService;

    public CookRecipeCommandHandler(IRecipeService recipeService)
    {
        _recipeService = recipeService;
    }

    public async Task<List<string>> HandleAsync(CookRecipeCommand command, CancellationToken cancellationToken = default)
    {
        return await _recipeService.CookRecipeAsync(command.RecipeId, command.Servings);
    }
}
