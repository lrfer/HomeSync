using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Recipes;

// --- Queries ---

public record GetAllRecipesQuery : IQuery<List<Recipe>>;

public record GetRecipeByIdQuery(string Id) : IQuery<Recipe?>;

/// <summary>Busca várias receitas do perfil ativo em uma única consulta (evita N+1).</summary>
public record GetRecipesByIdsQuery(IReadOnlyCollection<string> Ids) : IQuery<List<Recipe>>;

public record SearchRecipesQuery(string Query) : IQuery<List<Recipe>>;

public record GetRecipesByCategoryQuery(string Category) : IQuery<List<Recipe>>;

public record GetRecipesByTagsQuery(List<string> Tags) : IQuery<List<Recipe>>;

public record GetRecipesByAvailableIngredientsQuery(List<PantryItem> PantryItems, bool ExactMatch) : IQuery<List<Recipe>>;

// --- Handlers ---

public class GetAllRecipesQueryHandler : IQueryHandler<GetAllRecipesQuery, List<Recipe>>
{
    private readonly IRecipeRepository _recipeRepository;
    private readonly IUserContext _userContext;

    public GetAllRecipesQueryHandler(IRecipeRepository recipeRepository, IUserContext userContext)
    {
        _recipeRepository = recipeRepository;
        _userContext = userContext;
    }

    public async Task<List<Recipe>> HandleAsync(GetAllRecipesQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var items = await _recipeRepository.FindAsync(r => 
            string.IsNullOrEmpty(profileId) || r.ProfileId == profileId);
        return items.OrderByDescending(r => r.CreatedAt).ToList();
    }
}

public class GetRecipeByIdQueryHandler : IQueryHandler<GetRecipeByIdQuery, Recipe?>
{
    private readonly IRecipeRepository _recipeRepository;
    private readonly IUserContext _userContext;

    public GetRecipeByIdQueryHandler(IRecipeRepository recipeRepository, IUserContext userContext)
    {
        _recipeRepository = recipeRepository;
        _userContext = userContext;
    }

    public async Task<Recipe?> HandleAsync(GetRecipeByIdQuery query, CancellationToken cancellationToken = default)
    {
        var recipe = await _recipeRepository.GetByIdAsync(query.Id);
        if (recipe == null) return null;

        var profileId = _userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(profileId) && recipe.ProfileId != profileId)
        {
            throw new Exceptions.ForbiddenException("Acesso negado: esta receita não pertence ao seu perfil.");
        }

        return recipe;
    }
}

public class GetRecipesByIdsQueryHandler : IQueryHandler<GetRecipesByIdsQuery, List<Recipe>>
{
    private readonly IRecipeRepository _recipeRepository;
    private readonly IUserContext _userContext;

    public GetRecipesByIdsQueryHandler(IRecipeRepository recipeRepository, IUserContext userContext)
    {
        _recipeRepository = recipeRepository;
        _userContext = userContext;
    }

    public async Task<List<Recipe>> HandleAsync(GetRecipesByIdsQuery query, CancellationToken cancellationToken = default)
    {
        var ids = query.Ids.Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
        if (ids.Count == 0) return new List<Recipe>();

        var profileId = _userContext.ActiveProfileId;
        return await _recipeRepository.FindAsync(r =>
            ids.Contains(r.Id!) &&
            (string.IsNullOrEmpty(profileId) || r.ProfileId == profileId));
    }
}

public class SearchRecipesQueryHandler : IQueryHandler<SearchRecipesQuery, List<Recipe>>
{
    private readonly IRecipeRepository _recipeRepository;
    private readonly IUserContext _userContext;

    public SearchRecipesQueryHandler(IRecipeRepository recipeRepository, IUserContext userContext)
    {
        _recipeRepository = recipeRepository;
        _userContext = userContext;
    }

    public async Task<List<Recipe>> HandleAsync(SearchRecipesQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        return await _recipeRepository.SearchByProfileAsync(query.Query, profileId);
    }
}

public class GetRecipesByCategoryQueryHandler : IQueryHandler<GetRecipesByCategoryQuery, List<Recipe>>
{
    private readonly IRecipeRepository _recipeRepository;
    private readonly IUserContext _userContext;

    public GetRecipesByCategoryQueryHandler(IRecipeRepository recipeRepository, IUserContext userContext)
    {
        _recipeRepository = recipeRepository;
        _userContext = userContext;
    }

    public async Task<List<Recipe>> HandleAsync(GetRecipesByCategoryQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        return await _recipeRepository.GetByCategoryAndProfileAsync(query.Category, profileId);
    }
}

public class GetRecipesByTagsQueryHandler : IQueryHandler<GetRecipesByTagsQuery, List<Recipe>>
{
    private readonly IRecipeRepository _recipeRepository;
    private readonly IUserContext _userContext;

    public GetRecipesByTagsQueryHandler(IRecipeRepository recipeRepository, IUserContext userContext)
    {
        _recipeRepository = recipeRepository;
        _userContext = userContext;
    }

    public async Task<List<Recipe>> HandleAsync(GetRecipesByTagsQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        return await _recipeRepository.GetByTagsAndProfileAsync(query.Tags, profileId);
    }
}

public class GetRecipesByAvailableIngredientsQueryHandler : IQueryHandler<GetRecipesByAvailableIngredientsQuery, List<Recipe>>
{
    private readonly IMediatorBus _mediator;

    public GetRecipesByAvailableIngredientsQueryHandler(IMediatorBus mediator)
    {
        _mediator = mediator;
    }

    public async Task<List<Recipe>> HandleAsync(GetRecipesByAvailableIngredientsQuery query, CancellationToken cancellationToken = default)
    {
        var allRecipes = await _mediator.QueryAsync(new GetAllRecipesQuery(), cancellationToken);
        var pantryDict = query.PantryItems
            .ToDictionary(p => p.Name.ToLowerInvariant(), p => p);

        return allRecipes.Where(recipe =>
        {
            var matched = recipe.Ingredients.Count(ingredient =>
            {
                var name = ingredient.Name.ToLowerInvariant();
                // Checar ingrediente principal
                if (pantryDict.ContainsKey(name) && pantryDict[name].Quantity >= ingredient.Quantity)
                    return true;
                // Checar substitutos
                return ingredient.Alternatives.Any(alt =>
                    pantryDict.ContainsKey(alt.Name.ToLowerInvariant()) &&
                    pantryDict[alt.Name.ToLowerInvariant()].Quantity >= alt.Quantity);
            });

            return query.ExactMatch
                ? matched == recipe.Ingredients.Count
                : matched > 0;
        }).ToList();
    }
}
