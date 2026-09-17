using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Diet.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Diet;

// --- Commands ---

public record UpsertDietLogCommand(DietLog DietLog) : ICommand<DietLog>;

public record AddDietLogEntryCommand(DateTime Date, DietEntry Entry) : ICommand<DietLog>;

public record DeleteDietLogCommand(string Id) : ICommand;

// --- Handlers ---

public class UpsertDietLogCommandHandler : ICommandHandler<UpsertDietLogCommand, DietLog>
{
    private readonly IDietLogWriter _dietLogWriter;

    public UpsertDietLogCommandHandler(IDietLogWriter dietLogWriter)
    {
        _dietLogWriter = dietLogWriter;
    }

    public Task<DietLog> HandleAsync(UpsertDietLogCommand command, CancellationToken cancellationToken = default)
        => _dietLogWriter.UpsertAsync(command.DietLog, cancellationToken);
}

public class AddDietLogEntryCommandHandler : ICommandHandler<AddDietLogEntryCommand, DietLog>
{
    private readonly IMediatorBus _mediator;
    private readonly IDietLogWriter _dietLogWriter;

    public AddDietLogEntryCommandHandler(IMediatorBus mediator, IDietLogWriter dietLogWriter)
    {
        _mediator = mediator;
        _dietLogWriter = dietLogWriter;
    }

    public async Task<DietLog> HandleAsync(AddDietLogEntryCommand command, CancellationToken cancellationToken = default)
    {
        var targetDate = DateTime.SpecifyKind(command.Date.Date, DateTimeKind.Utc);
        // QueryAsync é leitura (não abre transação) → sem problema de aninhamento.
        var log = await _mediator.QueryAsync(new GetDietLogByDateQuery(targetDate), cancellationToken) ?? new DietLog
        {
            Date = targetDate
        };
        log.AddEntry(command.Entry);
        // R17-B4: grava direto pelo writer no MESMO escopo/UoW (o writer atribui ProfileId),
        // em vez de despachar UpsertDietLogCommand pelo bus (sub-transação aninhada).
        return await _dietLogWriter.UpsertAsync(log, cancellationToken);
    }
}

public class DeleteDietLogCommandHandler : ICommandHandler<DeleteDietLogCommand>
{
    private readonly IDietLogRepository _dietLogRepository;
    private readonly IUserContext _userContext;

    public DeleteDietLogCommandHandler(IDietLogRepository dietLogRepository, IUserContext userContext)
    {
        _dietLogRepository = dietLogRepository;
        _userContext = userContext;
    }

    public async Task HandleAsync(DeleteDietLogCommand command, CancellationToken cancellationToken = default)
    {
        var log = await _dietLogRepository.GetByIdAsync(command.Id, cancellationToken);
        if (log == null) return; // idempotente

        // R17-S2: só exclui diário do perfil ativo do chamador (fecha IDOR de escrita entre perfis).
        // Fail-closed: o guard é a favor do DONO do registro, não do chamador. Um log SEM ProfileId
        // é legado (pré-perfis) e permanece excluível; um log COM dono exige match — se o chamador
        // não tem ActiveProfileId (nunca acontece p/ request autenticado, cai em UserId), nega.
        var profileId = _userContext.GetRequiredActiveProfileId();
        if (!string.IsNullOrEmpty(log.ProfileId) && log.ProfileId != profileId)
        {
            throw new Exceptions.ForbiddenException("error.accessDeniedNotYourProfile");
        }

        await _dietLogRepository.DeleteAsync(command.Id, cancellationToken);
    }
}
