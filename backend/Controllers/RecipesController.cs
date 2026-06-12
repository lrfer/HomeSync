using AutoMapper;
using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Hubs;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Controllers;

public class RecipesController : BaseApiController
{
    private readonly IRecipeService _recipeService;
    private readonly IPantryService _pantryService;
    private readonly IMapper _mapper;
    private readonly IHubContext<SyncHub> _hubContext;
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly UnitConverterService _unitConverterService;
    private readonly IUserContext _userContext;

    public RecipesController(
        IRecipeService recipeService,
        IPantryService pantryService,
        IMapper mapper,
        IHubContext<SyncHub> hubContext,
        IRepository<FamilyAuditLog> auditLogRepository,
        UnitConverterService unitConverterService,
        IUserContext userContext)
    {
        _recipeService = recipeService;
        _pantryService = pantryService;
        _mapper = mapper;
        _hubContext = hubContext;
        _auditLogRepository = auditLogRepository;
        _unitConverterService = unitConverterService;
        _userContext = userContext;
    }



    [HttpGet]
    public async Task<ActionResult<List<RecipeDto>>> GetAll()
    {
        var recipes = await _recipeService.GetAllAsync();
        return Ok(_mapper.Map<List<RecipeDto>>(recipes));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<RecipeDto>> GetById(string id)
    {
        var recipe = await _recipeService.GetByIdAsync(id);
        return recipe is null ? NotFound() : Ok(_mapper.Map<RecipeDto>(recipe));
    }

    [HttpGet("search")]
    public async Task<ActionResult<List<RecipeDto>>> Search([FromQuery] string q)
    {
        var recipes = await _recipeService.SearchAsync(q);
        return Ok(_mapper.Map<List<RecipeDto>>(recipes));
    }

    [HttpGet("category/{category}")]
    public async Task<ActionResult<List<RecipeDto>>> GetByCategory(string category)
    {
        var recipes = await _recipeService.GetByCategoryAsync(category);
        return Ok(_mapper.Map<List<RecipeDto>>(recipes));
    }

    [HttpGet("tags")]
    public async Task<ActionResult<List<RecipeDto>>> GetByTags([FromQuery] List<string> tags)
    {
        var recipes = await _recipeService.GetByTagsAsync(tags);
        return Ok(_mapper.Map<List<RecipeDto>>(recipes));
    }

    /// <summary>
    /// Filtra receitas por ingredientes disponíveis na dispensa do usuário.
    /// </summary>
    [HttpGet("available")]
    public async Task<ActionResult<List<RecipeDto>>> GetAvailable([FromQuery] bool exactMatch = false)
    {
        var pantryItems = await _pantryService.GetAllAsync();
        var recipes = await _recipeService.GetByAvailableIngredientsAsync(pantryItems, exactMatch);
        return Ok(_mapper.Map<List<RecipeDto>>(recipes));
    }

    [HttpPost]
    public async Task<ActionResult<RecipeDto>> Create(RecipeDto recipeDto)
    {
        var recipe = _mapper.Map<Recipe>(recipeDto);
        var created = await _recipeService.CreateAsync(recipe);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, _mapper.Map<RecipeDto>(created));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, RecipeDto recipeDto)
    {
        var existing = await _recipeService.GetByIdAsync(id);
        if (existing is null) return NotFound();

        var recipe = _mapper.Map<Recipe>(recipeDto);
        recipe.Id = id;
        await _recipeService.UpdateAsync(id, recipe);
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        var existing = await _recipeService.GetByIdAsync(id);
        if (existing is null) return NotFound();
        await _recipeService.DeleteAsync(id);
        return NoContent();
    }

    [HttpPost("{id}/cook")]
    public async Task<IActionResult> Cook(string id, [FromQuery] int servings = 1)
    {
        var recipe = await _recipeService.GetByIdAsync(id);
        if (recipe is null) return NotFound();

        var profileId = _userContext.ActiveProfileId;
        var pantryItems = await _pantryService.GetAllAsync();
        double multiplier = (double)servings / Math.Max(recipe.Servings, 1);
        var actionsLog = new List<string>();

        foreach (var ing in recipe.Ingredients)
        {
            var requiredQty = ing.Quantity * multiplier;
            var cleanIngName = ing.Name.ToLowerInvariant().Trim();

            var matchedItem = pantryItems.FirstOrDefault(p => p.Name.ToLowerInvariant().Trim() == cleanIngName)
                ?? pantryItems.FirstOrDefault(p => p.MatchPatterns != null && p.MatchPatterns.Any(pat => pat.ToLowerInvariant().Trim() == cleanIngName));

            if (matchedItem != null && matchedItem.Id != null)
            {
                double finalRequiredQty = requiredQty;
                if (!string.Equals(ing.Unit, matchedItem.Unit, StringComparison.OrdinalIgnoreCase))
                {
                    finalRequiredQty = _unitConverterService.Convert(ing.Name, requiredQty, ing.Unit, matchedItem.Unit);
                }

                double deductQty = Math.Min(matchedItem.Quantity, finalRequiredQty);
                if (deductQty > 0)
                {
                    await _pantryService.DeductQuantityAsync(matchedItem.Id, deductQty);
                    actionsLog.Add($"{deductQty} {matchedItem.Unit} de {matchedItem.Name}");
                }
            }
        }

        if (!string.IsNullOrEmpty(profileId))
        {
            await _hubContext.Clients.Group(profileId).SendAsync("PantryUpdated");

            string actionText = $"cozinhou a receita '{recipe.Title}' ({servings} porção/porções)";
            if (actionsLog.Count > 0)
            {
                actionText += $", dando baixa em: {string.Join(", ", actionsLog)}";
            }
            
            var actionUserId = _userContext.UserId ?? Request.Headers["X-User-Id"].ToString();
            if (!string.IsNullOrEmpty(actionUserId))
            {
                var actionUserName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
                await _auditLogRepository.CreateAsync(new FamilyAuditLog
                {
                    FamilyId = profileId,
                    UserId = actionUserId,
                    UserName = actionUserName,
                    Action = actionText,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        return Ok(new { success = true, deducted = actionsLog });
    }
}
