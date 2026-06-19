using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Hubs;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Recipes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Authorization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HomeSync.Api.Controllers;

[Authorize(Policy = "RequiresRecipes")]
public class RecipesController : BaseApiController
{
    private readonly IHubContext<SyncHub> _hubContext;
    private readonly UnitConverterService _unitConverterService;
    private readonly IUserContext _userContext;

    public RecipesController(
        IHubContext<SyncHub> hubContext,
        UnitConverterService unitConverterService,
        IUserContext userContext)
    {
        _hubContext = hubContext;
        _unitConverterService = unitConverterService;
        _userContext = userContext;
    }

    /// <summary>
    /// Retorna todas as receitas cadastradas da família.
    /// </summary>
    /// <response code="200">Lista de receitas retornada com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet]
    [ProducesResponseType(typeof(HomeSync.Api.DTOs.Responses.PagedResult<RecipeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<HomeSync.Api.DTOs.Responses.PagedResult<RecipeDto>>> GetAll([FromQuery] int? page = null, [FromQuery] int? pageSize = null)
    {
        var pagedRecipes = await Mediator.QueryAsync(new GetAllRecipesQuery(page, pageSize));
        var mappedItems = Mapper.Map<List<RecipeDto>>(pagedRecipes.Items);
        return Ok(new HomeSync.Api.DTOs.Responses.PagedResult<RecipeDto>
        {
            Items = mappedItems,
            CurrentPage = pagedRecipes.CurrentPage,
            PageSize = pagedRecipes.PageSize,
            TotalItems = pagedRecipes.TotalItems,
            TotalPages = pagedRecipes.TotalPages
        });
    }

    /// <summary>
    /// Retorna os detalhes de uma receita específica pelo ID.
    /// </summary>
    /// <param name="id">ID da receita culinária.</param>
    /// <response code="200">Receita retornada com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Receita não encontrada.</response>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(RecipeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecipeDto>> GetById(string id)
    {
        var recipe = await Mediator.QueryAsync(new GetRecipeByIdQuery(id));
        return OkMapOrNotFound<RecipeDto>(recipe, $"Receita culinária com ID '{id}' não foi encontrada.");
    }

    /// <summary>
    /// Pesquisa receitas com termos de busca (no título, descrição, etc) associadas ao perfil.
    /// </summary>
    /// <param name="q">O termo de busca de texto.</param>
    /// <response code="200">Receitas correspondentes retornadas com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("search")]
    [ProducesResponseType(typeof(List<RecipeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<RecipeDto>>> Search([FromQuery] string q)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            var pagedRecipes = await Mediator.QueryAsync(new GetAllRecipesQuery());
            return OkMap<List<RecipeDto>>(pagedRecipes.Items);
        }
        var results = await Mediator.QueryAsync(new SearchRecipesQuery(q));
        return OkMap<List<RecipeDto>>(results);
    }

    /// <summary>
    /// Filtra receitas por uma categoria específica (ex: Sobremesa, Almoço).
    /// </summary>
    /// <param name="category">Nome da categoria.</param>
    /// <response code="200">Lista de receitas da categoria retornada com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("category/{category}")]
    [ProducesResponseType(typeof(List<RecipeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<RecipeDto>>> GetByCategory(string category)
    {
        var recipes = await Mediator.QueryAsync(new GetRecipesByCategoryQuery(category));
        return OkMap<List<RecipeDto>>(recipes);
    }

    /// <summary>
    /// Filtra receitas que possuam todas ou algumas das tags especificadas.
    /// </summary>
    /// <param name="tags">Lista de tags de interesse.</param>
    /// <response code="200">Lista de receitas filtradas retornada com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("tags")]
    [ProducesResponseType(typeof(List<RecipeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<RecipeDto>>> GetByTags([FromQuery] List<string> tags)
    {
        if (tags == null || tags.Count == 0)
        {
            var pagedRecipes = await Mediator.QueryAsync(new GetAllRecipesQuery());
            return OkMap<List<RecipeDto>>(pagedRecipes.Items);
        }
        var results = await Mediator.QueryAsync(new GetRecipesByTagsQuery(tags));
        return OkMap<List<RecipeDto>>(results);
    }

    /// <summary>
    /// Filtra receitas por ingredientes disponíveis na despensa da família.
    /// </summary>
    /// <param name="exactMatch">Se true, retorna apenas receitas em que o usuário possui todos os ingredientes em quantidade suficiente.</param>
    /// <response code="200">Lista de receitas sugeridas com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("available")]
    [ProducesResponseType(typeof(List<RecipeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<RecipeDto>>> GetAvailable([FromQuery] bool exactMatch = false)
    {
        var pantryItems = await Mediator.QueryAsync(new HomeSync.Api.Features.Pantry.GetPantryItemsQuery());
        var recipes = await Mediator.QueryAsync(new GetRecipesByAvailableIngredientsQuery(pantryItems, exactMatch));

        var pantryDict = pantryItems.ToDictionary(p => p.Name.ToLowerInvariant(), p => p);
        var expiryThreshold = DateTime.UtcNow.AddDays(3);
        var expiringNames = pantryItems
            .Where(p => p.ExpirationDate.HasValue && p.ExpirationDate.Value <= expiryThreshold)
            .Select(p => p.Name.ToLowerInvariant())
            .ToHashSet();

        var dtos = recipes.Select(recipe =>
        {
            var dto = Mapper.Map<RecipeDto>(recipe);
            if (recipe.Ingredients.Count > 0)
            {
                var matched = recipe.Ingredients.Count(ing =>
                {
                    var name = ing.Name.ToLowerInvariant();
                    if (pantryDict.TryGetValue(name, out var p) && p.Quantity >= ing.Quantity) return true;
                    return ing.Alternatives.Any(alt =>
                        pantryDict.TryGetValue(alt.Name.ToLowerInvariant(), out var ap) && ap.Quantity >= alt.Quantity);
                });
                dto.MatchPercentage = Math.Round((double)matched / recipe.Ingredients.Count * 100, 1);
                dto.UrgencyScore = recipe.Ingredients.Count(ing =>
                    expiringNames.Contains(ing.Name.ToLowerInvariant()) ||
                    ing.Alternatives.Any(alt => expiringNames.Contains(alt.Name.ToLowerInvariant())));
            }
            return dto;
        })
        .OrderByDescending(d => d.UrgencyScore)
        .ThenByDescending(d => d.MatchPercentage)
        .ToList();

        return Ok(dtos);
    }

    /// <summary>
    /// Cria e adiciona uma nova receita.
    /// </summary>
    /// <param name="recipeDto">Dados da nova receita.</param>
    /// <response code="201">Receita criada com sucesso.</response>
    /// <response code="400">Dados inválidos fornecidos.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost]
    [ProducesResponseType(typeof(RecipeDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<RecipeDto>> Create(RecipeDto recipeDto)
    {
        var recipe = Mapper.Map<Recipe>(recipeDto);
        var created = await Mediator.SendAsync(new CreateRecipeCommand(recipe));
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, Mapper.Map<RecipeDto>(created));
    }

    /// <summary>
    /// Atualiza uma receita existente pelo ID.
    /// </summary>
    /// <param name="id">ID da receita a ser atualizada.</param>
    /// <param name="recipeDto">Novos dados da receita.</param>
    /// <response code="204">Receita atualizada com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Receita não encontrada.</response>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(string id, RecipeDto recipeDto)
    {
        var existing = await Mediator.QueryAsync(new GetRecipeByIdQuery(id));
        if (existing is null)
        {
            throw new Exceptions.NotFoundException("error.recipeNotFound");
        }

        var recipe = Mapper.Map<Recipe>(recipeDto);
        recipe.Id = id;
        await Mediator.SendAsync(new UpdateRecipeCommand(id, recipe));
        return NoContent();
    }

    /// <summary>
    /// Remove uma receita por ID.
    /// </summary>
    /// <param name="id">ID da receita a ser removida.</param>
    /// <response code="204">Receita removida com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Receita não encontrada.</response>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var existing = await Mediator.QueryAsync(new GetRecipeByIdQuery(id));
        if (existing is null)
        {
            throw new Exceptions.NotFoundException("error.recipeNotFound");
        }
        await Mediator.SendAsync(new DeleteRecipeCommand(id));
        return NoContent();
    }

    /// <summary>
    /// Realiza a preparação de uma receita, deduzindo proporcionalmente os ingredientes consumidos da despensa.
    /// </summary>
    /// <param name="id">ID da receita a ser preparada.</param>
    /// <param name="servings">Quantidade de porções a preparar.</param>
    /// <response code="200">Receita preparada com sucesso. Retorna logs da dedução de ingredientes.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="440">Ingrediente em estoque insuficiente ou não encontrado.</response>
    /// <response code="404">Receita não encontrada.</response>
    [HttpPost("{id}/cook")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cook(string id, [FromQuery] int servings = 1)
    {
        try
        {
            var command = new HomeSync.Api.Commands.CookRecipeCommand(id, servings);
            var actionsLog = await Mediator.SendAsync(command);
            
            var profileId = _userContext.ActiveProfileId;
            if (!string.IsNullOrEmpty(profileId))
            {
                await _hubContext.Clients.Group(profileId).SendAsync("PantryUpdated");
            }

            return Ok(new { success = true, deducted = actionsLog });
        }
        catch (KeyNotFoundException ex)
        {
            throw new Exceptions.NotFoundException(ex.Message);
        }
    }
}
