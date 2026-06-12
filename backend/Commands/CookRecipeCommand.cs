using System.Collections.Generic;
using HomeSync.Api.Architecture.CQRS;

namespace HomeSync.Api.Commands;

public record CookRecipeCommand(string RecipeId, int Servings) : ICommand<List<string>>;
