using AutoMapper;
using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Controllers;

public class DietController : BaseApiController
{
    private readonly IDietService _dietService;
    private readonly IMealPlanService _mealPlanService;
    private readonly IPantryService _pantryService;
    private readonly IRecipeService _recipeService;
    private readonly IMapper _mapper;

    public DietController(
        IDietService dietService,
        IMealPlanService mealPlanService,
        IPantryService pantryService,
        IRecipeService recipeService,
        IMapper mapper)
    {
        _dietService = dietService;
        _mealPlanService = mealPlanService;
        _pantryService = pantryService;
        _recipeService = recipeService;
        _mapper = mapper;
    }

    // =========================================================
    // DIET LOG ENDPOINTS — api/diet/...
    // =========================================================

    /// <summary>Retorna o diário de dieta de uma data específica.</summary>
    [HttpGet("{date}")]
    public async Task<ActionResult<DietLogDto>> GetByDate(DateTime date)
    {
        var log = await _dietService.GetByDateAsync(date);
        return log is null ? NotFound() : Ok(_mapper.Map<DietLogDto>(log));
    }

    /// <summary>Retorna registros de dieta num intervalo de datas (para gráficos).</summary>
    [HttpGet("range")]
    public async Task<ActionResult<List<DietLogDto>>> GetByRange(
        [FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var logs = await _dietService.GetByDateRangeAsync(from, to);
        return Ok(_mapper.Map<List<DietLogDto>>(logs));
    }

    /// <summary>Adiciona uma entrada (receita ou produto isolado) ao diário de um dia.</summary>
    [HttpPost("{date}/entries")]
    public async Task<ActionResult<DietLogDto>> AddEntry(
        DateTime date, DietEntry entry)
    {
        var log = await _dietService.AddEntryAsync(date, entry);
        return Ok(_mapper.Map<DietLogDto>(log));
    }

    /// <summary>Cria ou substitui o diário completo de um dia.</summary>
    [HttpPut]
    public async Task<ActionResult<DietLogDto>> Upsert(DietLogDto dietLogDto)
    {
        var dietLog = _mapper.Map<DietLog>(dietLogDto);
        var result = await _dietService.UpsertAsync(dietLog);
        return Ok(_mapper.Map<DietLogDto>(result));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        await _dietService.DeleteAsync(id);
        return NoContent();
    }

    // =========================================================
    // MEAL PLAN ENDPOINTS — api/diet/plan/...
    // =========================================================

    /// <summary>Retorna o plano semanal de uma semana específica.</summary>
    [HttpGet("plan/{weekStart}")]
    public async Task<ActionResult<MealPlanDto>> GetPlanByWeek(DateTime weekStart)
    {
        var plan = await _mealPlanService.GetByWeekAsync(weekStart);
        return plan is null ? NotFound() : Ok(_mapper.Map<MealPlanDto>(plan));
    }

    /// <summary>Gera e salva um plano semanal inteligente de refeições usando IA (Gemini).</summary>
    [HttpPost("plan/{weekStart}/generate-ai")]
    public async Task<ActionResult<MealPlanDto>> GenerateAiPlan(DateTime weekStart)
    {
        var recipes = await _recipeService.GetAllAsync();
        var pantry = await _pantryService.GetAllAsync();
        
        var iaService = HttpContext.RequestServices.GetRequiredService<IIAService>();
        var generatedPlan = await iaService.GenerateWeeklyMealPlanAsync(recipes, pantry, weekStart);
        
        var result = await _mealPlanService.UpsertAsync(generatedPlan);
        return Ok(_mapper.Map<MealPlanDto>(result));
    }

    /// <summary>Cria ou atualiza o plano semanal.</summary>
    [HttpPut("plan")]
    public async Task<ActionResult<MealPlanDto>> UpsertPlan(MealPlanDto planDto)
    {
        var plan = _mapper.Map<MealPlan>(planDto);
        var result = await _mealPlanService.UpsertAsync(plan);
        return Ok(_mapper.Map<MealPlanDto>(result));
    }

    /// <summary>Remove um plano semanal pelo ID.</summary>
    [HttpDelete("plan/{id}")]
    public async Task<IActionResult> DeletePlan(string id)
    {
        await _mealPlanService.DeleteAsync(id);
        return NoContent();
    }

    /// <summary>
    /// Gera a lista de compras cruzando os ingredientes das receitas planejadas
    /// com os itens disponíveis na dispensa.
    /// </summary>
    [HttpGet("plan/{weekStart}/shopping-list")]
    public async Task<ActionResult<List<object>>> GetShoppingList(
        DateTime weekStart)
    {
        var plan = await _mealPlanService.GetByWeekAsync(weekStart);
        if (plan is null)
        {
            return NotFound(new { message = "Não há um plano de refeições cadastrado para esta semana. Crie ou agende refeições no quadro semanal primeiro para poder gerar a lista de compras!" });
        }

        var pantryItems = await _pantryService.GetAllAsync();
        var pantryDict = pantryItems.ToDictionary(p => p.Name.ToLowerInvariant(), p => p);

        // Consolidar todos os ingredientes necessários
        var needed = new Dictionary<string, (double Quantity, string Unit)>();
        foreach (var entry in plan.Entries)
        {
            var recipe = await _recipeService.GetByIdAsync(entry.RecipeId);
            if (recipe is null) continue;

            var multiplier = (double)entry.Servings / Math.Max(recipe.Servings, 1);
            foreach (var ing in recipe.Ingredients)
            {
                var name = ing.Name.ToLowerInvariant();
                var qty = ing.Quantity * multiplier;
                if (needed.ContainsKey(name))
                    needed[name] = (needed[name].Quantity + qty, ing.Unit);
                else
                    needed[name] = (qty, ing.Unit);
            }
        }

        // Subtrair o que já existe na dispensa e calcular custo estimado
        var shoppingList = needed
            .Select(kvp =>
            {
                var name = kvp.Key;
                var required = kvp.Value.Quantity;
                var unit = kvp.Value.Unit;

                double inStock = 0;
                double unitPrice = 0;

                if (pantryDict.TryGetValue(name, out var pantryItem))
                {
                    inStock = pantryItem.Quantity;
                    if (pantryItem.Price.HasValue && pantryItem.Quantity > 0)
                    {
                        unitPrice = pantryItem.Price.Value / pantryItem.Quantity;
                    }
                }

                var toBuy = Math.Max(0, required - inStock);
                var estimatedCost = toBuy * unitPrice;

                return new
                {
                    name,
                    needed = toBuy,
                    unit,
                    required,
                    inStock,
                    estimatedCost
                };
            })
            .Where(item => item.needed > 0)
            .Cast<object>()
            .ToList();

        return Ok(shoppingList);
    }
}
