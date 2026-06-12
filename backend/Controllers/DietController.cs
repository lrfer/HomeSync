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

    /// <summary>
    /// Retorna o diário de dieta de uma data específica.
    /// </summary>
    /// <param name="date">A data para consulta.</param>
    /// <response code="200">Diário retornado com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Diário não encontrado para a data.</response>
    [HttpGet("{date}")]
    [ProducesResponseType(typeof(DietLogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DietLogDto>> GetByDate(DateTime date)
    {
        var log = await _dietService.GetByDateAsync(date);
        return log is null ? NotFound() : Ok(_mapper.Map<DietLogDto>(log));
    }

    /// <summary>
    /// Retorna registros de dieta num intervalo de datas (para gráficos/evolução).
    /// </summary>
    /// <param name="from">Data inicial do intervalo.</param>
    /// <param name="to">Data final do intervalo.</param>
    /// <response code="200">Lista de registros retornada com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("range")]
    [ProducesResponseType(typeof(List<DietLogDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<DietLogDto>>> GetByRange(
        [FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var logs = await _dietService.GetByDateRangeAsync(from, to);
        return Ok(_mapper.Map<List<DietLogDto>>(logs));
    }

    /// <summary>
    /// Adiciona uma entrada (receita ou produto isolado) ao diário de um dia.
    /// </summary>
    /// <param name="date">A data do diário a ser alterado.</param>
    /// <param name="entry">Os detalhes da entrada a ser consumida.</param>
    /// <response code="200">Entrada adicionada e diário recalculado com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost("{date}/entries")]
    [ProducesResponseType(typeof(DietLogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DietLogDto>> AddEntry(
        DateTime date, DietEntry entry)
    {
        var log = await _dietService.AddEntryAsync(date, entry);
        return Ok(_mapper.Map<DietLogDto>(log));
    }

    /// <summary>
    /// Cria ou substitui o diário completo de um dia (incluindo metas e consumo).
    /// </summary>
    /// <param name="dietLogDto">Dados completos do diário.</param>
    /// <response code="200">Diário criado ou atualizado com sucesso.</response>
    /// <response code="400">Dados inválidos fornecidos.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPut]
    [ProducesResponseType(typeof(DietLogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DietLogDto>> Upsert(DietLogDto dietLogDto)
    {
        var dietLog = _mapper.Map<DietLog>(dietLogDto);
        var result = await _dietService.UpsertAsync(dietLog);
        return Ok(_mapper.Map<DietLogDto>(result));
    }

    /// <summary>
    /// Remove um diário de dieta por ID.
    /// </summary>
    /// <param name="id">ID do diário de dieta a ser excluído.</param>
    /// <response code="204">Diário excluído com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(string id)
    {
        await _dietService.DeleteAsync(id);
        return NoContent();
    }

    // =========================================================
    // MEAL PLAN ENDPOINTS — api/diet/plan/...
    // =========================================================

    /// <summary>
    /// Retorna o plano semanal de refeições de uma semana específica.
    /// </summary>
    /// <param name="weekStart">Data de início da semana (segunda-feira).</param>
    /// <response code="200">Plano semanal retornado com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Nenhum plano encontrado para a semana.</response>
    [HttpGet("plan/{weekStart}")]
    [ProducesResponseType(typeof(MealPlanDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MealPlanDto>> GetPlanByWeek(DateTime weekStart)
    {
        var plan = await _mealPlanService.GetByWeekAsync(weekStart);
        return plan is null ? NotFound() : Ok(_mapper.Map<MealPlanDto>(plan));
    }

    /// <summary>
    /// Gera e salva um plano semanal inteligente de refeições usando IA (Gemini) com base no estoque e receitas.
    /// </summary>
    /// <param name="weekStart">Data de início da semana correspondente.</param>
    /// <response code="200">Plano semanal gerado com sucesso por IA.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost("plan/{weekStart}/generate-ai")]
    [ProducesResponseType(typeof(MealPlanDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MealPlanDto>> GenerateAiPlan(DateTime weekStart)
    {
        var result = await _mealPlanService.GenerateAiPlanAsync(weekStart);
        return Ok(_mapper.Map<MealPlanDto>(result));
    }

    /// <summary>
    /// Cria ou atualiza o plano semanal de refeições.
    /// </summary>
    /// <param name="planDto">Dados do plano de refeições.</param>
    /// <response code="200">Plano criado ou atualizado com sucesso.</response>
    /// <response code="400">Dados inválidos fornecidos.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPut("plan")]
    [ProducesResponseType(typeof(MealPlanDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MealPlanDto>> UpsertPlan(MealPlanDto planDto)
    {
        var plan = _mapper.Map<MealPlan>(planDto);
        var result = await _mealPlanService.UpsertAsync(plan);
        return Ok(_mapper.Map<MealPlanDto>(result));
    }

    /// <summary>
    /// Remove um plano semanal pelo ID.
    /// </summary>
    /// <param name="id">ID do plano de refeições a ser removido.</param>
    /// <response code="204">Plano removido com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpDelete("plan/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeletePlan(string id)
    {
        await _mealPlanService.DeleteAsync(id);
        return NoContent();
    }

    /// <summary>
    /// Gera a lista de compras cruzando os ingredientes das receitas planejadas com os itens disponíveis na despensa da família.
    /// </summary>
    /// <param name="weekStart">Data de início da semana planejada.</param>
    /// <response code="200">Previsão e lista de compras gerada com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Receitas do plano não encontradas no banco de dados.</response>
    [HttpGet("plan/{weekStart}/shopping-list")]
    [ProducesResponseType(typeof(List<ShoppingListPredictionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<ShoppingListPredictionDto>>> GetShoppingList(
        DateTime weekStart)
    {
        try
        {
            var shoppingList = await _mealPlanService.GenerateShoppingListAsync(weekStart);
            return Ok(shoppingList);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }
}

