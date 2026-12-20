using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Features.Workouts;
using HomeSync.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HomeSync.Api.Controllers;

/// <summary>
/// Divisões de treino (pastas de rotinas). Ficam sob a aba Dieta: o mesmo público e, no futuro,
/// o gasto do treino entra no saldo calórico do diário.
/// </summary>
[Authorize(Policy = "RequiresDiet")]
public class WorkoutsController : BaseApiController
{
    private readonly IMediatorBus _mediator;

    public WorkoutsController(IMediatorBus mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Lista as divisões do usuário, na ordem escolhida por ele.</summary>
    /// <response code="200">Lista retornada (vazia se não houver nenhuma).</response>
    [HttpGet("splits")]
    [ProducesResponseType(typeof(List<WorkoutSplitDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<WorkoutSplitDto>>> GetSplits()
    {
        var splits = await _mediator.QueryAsync(new GetWorkoutSplitsQuery());
        return OkMap<List<WorkoutSplitDto>>(splits);
    }

    /// <summary>Retorna uma divisão do usuário.</summary>
    /// <response code="200">Divisão encontrada.</response>
    /// <response code="404">Não existe ou é de outro usuário.</response>
    [HttpGet("splits/{id}")]
    [ProducesResponseType(typeof(WorkoutSplitDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkoutSplitDto>> GetSplit(string id)
    {
        var split = await _mediator.QueryAsync(new GetWorkoutSplitByIdQuery(id));
        return OkMap<WorkoutSplitDto>(split);
    }

    /// <summary>Cria uma divisão no topo da lista.</summary>
    /// <response code="200">Divisão criada.</response>
    /// <response code="400">Dados inválidos ou limite de divisões atingido.</response>
    [HttpPost("splits")]
    [ProducesResponseType(typeof(WorkoutSplitDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WorkoutSplitDto>> CreateSplit(WorkoutSplitDto dto)
    {
        var split = await _mediator.SendAsync(new CreateWorkoutSplitCommand(Mapper.Map<WorkoutSplit>(dto)));
        return OkMap<WorkoutSplitDto>(split);
    }

    /// <summary>Substitui nome, notas e rotinas de uma divisão (a posição não muda aqui).</summary>
    /// <response code="200">Divisão atualizada.</response>
    /// <response code="400">Dados inválidos.</response>
    /// <response code="404">Não existe ou é de outro usuário.</response>
    [HttpPut("splits/{id}")]
    [ProducesResponseType(typeof(WorkoutSplitDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkoutSplitDto>> UpdateSplit(string id, WorkoutSplitDto dto)
    {
        var split = await _mediator.SendAsync(new UpdateWorkoutSplitCommand(id, Mapper.Map<WorkoutSplit>(dto)));
        return OkMap<WorkoutSplitDto>(split);
    }

    /// <summary>Define a ordem das divisões. Precisa conter exatamente todas as do usuário.</summary>
    /// <response code="200">Lista na nova ordem.</response>
    /// <response code="400">Lista não confere com as divisões atuais.</response>
    [HttpPut("splits/order")]
    [ProducesResponseType(typeof(List<WorkoutSplitDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<WorkoutSplitDto>>> ReorderSplits(ReorderWorkoutSplitsRequest request)
    {
        var splits = await _mediator.SendAsync(new ReorderWorkoutSplitsCommand(request.OrderedIds));
        return OkMap<List<WorkoutSplitDto>>(splits);
    }

    /// <summary>Remove uma divisão (idempotente).</summary>
    /// <response code="204">Removida, ou já não existia.</response>
    [HttpDelete("splits/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteSplit(string id)
    {
        await _mediator.SendAsync(new DeleteWorkoutSplitCommand(id));
        return NoContent();
    }
}
