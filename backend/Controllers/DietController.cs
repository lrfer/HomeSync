using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Features.MealPlan;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace HomeSync.Api.Controllers;

[Authorize(Policy = "RequiresDiet")]
public class DietController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly IAiAssistantService _iaService;

    public DietController(IMediatorBus mediator, IAiAssistantService iaService)
    {
        _mediator = mediator;
        _iaService = iaService;
    }

    // =========================================================
    // DIET LOG ENDPOINTS — api/diet/...
    // =========================================================

    /// <summary>
    /// Retorna o diário de dieta de uma data específica, ou null se ainda não houver registro.
    /// </summary>
    /// <param name="date">A data para consulta.</param>
    /// <response code="200">Diário retornado com sucesso, ou null se não existe entrada para a data.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("{date}")]
    [ProducesResponseType(typeof(DietLogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DietLogDto?>> GetByDate(DateTime date)
    {
        var log = await _mediator.QueryAsync(new GetDietLogByDateQuery(date));
        if (log == null) return Ok(null);
        return Ok(Mapper.Map<DietLogDto>(log));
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
        var logs = await _mediator.QueryAsync(new GetDietLogsByRangeQuery(from, to));
        return OkMap<List<DietLogDto>>(logs);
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
        var log = await _mediator.SendAsync(new AddDietLogEntryCommand(date, entry));
        return OkMap<DietLogDto>(log);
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
        var dietLog = Mapper.Map<DietLog>(dietLogDto);
        var result = await _mediator.SendAsync(new UpsertDietLogCommand(dietLog));
        return OkMap<DietLogDto>(result);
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
        await _mediator.SendAsync(new DeleteDietLogCommand(id));
        return NoContent();
    }

    // =========================================================
    // OCR ENDPOINTS — api/diet/ocr-nutrition
    // =========================================================

    /// <summary>
    /// Extrai macronutrientes de uma imagem de tabela nutricional usando IA (Gemini).
    /// Retorna nome do alimento e macros por 100g para preenchimento do formulário do diário.
    /// </summary>
    /// <response code="200">Dados nutricionais extraídos com sucesso.</response>
    /// <response code="400">Nenhum arquivo enviado ou inválido.</response>
    [HttpPost("ocr-nutrition")]
    [RequestSizeLimit(Models.ApiLimits.MaxOcrFileSize)]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("OcrPolicy")]
    [ProducesResponseType(typeof(NutritionOcrResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> OcrNutrition(IFormFile file, CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
            throw new Exceptions.BadRequestException("error.noImageFileSent");

        byte[] fileBytes;
        using (var ms = new MemoryStream())
        {
            await file.CopyToAsync(ms, cancellationToken);
            fileBytes = ms.ToArray();
        }

        // R19-B3: valida a assinatura binária antes de encaminhar ao Gemini como imagem.
        if (!Helpers.ImageFileValidator.IsSupportedImage(fileBytes))
        {
            throw new Exceptions.BadRequestException("error.invalidImageFile");
        }

        string base64Image = Convert.ToBase64String(fileBytes);
        var result = await _iaService.ParseNutritionOcrAsync(base64Image, cancellationToken);
        return Ok(new { success = true, data = result });
    }

    // =========================================================
    // MEAL PLAN ENDPOINTS — api/diet/plan/...
    // =========================================================

    /// <summary>
    /// Retorna o plano semanal de refeições de uma semana específica, ou null se ainda não foi criado.
    /// </summary>
    /// <param name="weekStart">Data de início da semana (segunda-feira).</param>
    /// <response code="200">Plano semanal retornado com sucesso, ou null se não existe plano para a semana.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("plan/{weekStart}")]
    [ProducesResponseType(typeof(MealPlanDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MealPlanDto?>> GetPlanByWeek(DateTime weekStart)
    {
        var plan = await _mediator.QueryAsync(new GetMealPlanByWeekQuery(weekStart));
        if (plan == null) return Ok(null);
        return Ok(Mapper.Map<MealPlanDto>(plan));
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
        var result = await _mediator.SendAsync(new GenerateWeeklyMealPlanCommand(weekStart));
        return OkMap<MealPlanDto>(result);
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
        var plan = Mapper.Map<MealPlan>(planDto);
        var result = await _mediator.SendAsync(new UpsertMealPlanCommand(plan));
        return OkMap<MealPlanDto>(result);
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
        await _mediator.SendAsync(new DeleteMealPlanCommand(id));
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
            var shoppingList = await _mediator.QueryAsync(new GenerateMealPlanShoppingListQuery(weekStart));
            return Ok(shoppingList);
        }
        catch (KeyNotFoundException ex)
        {
            throw new Exceptions.NotFoundException(ex.Message);
        }
    }
}
