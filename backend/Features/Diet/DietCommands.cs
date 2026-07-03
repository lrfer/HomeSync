using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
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
    private readonly IDietLogRepository _dietLogRepository;
    private readonly IUserContext _userContext;

    public UpsertDietLogCommandHandler(IDietLogRepository dietLogRepository, IUserContext userContext)
    {
        _dietLogRepository = dietLogRepository;
        _userContext = userContext;
    }

    public async Task<DietLog> HandleAsync(UpsertDietLogCommand command, CancellationToken cancellationToken = default)
    {
        var dietLog = command.DietLog;
        var profileId = _userContext.ActiveProfileId;
        dietLog.ProfileId = profileId;
        dietLog.Date = DateTime.SpecifyKind(dietLog.Date.Date, DateTimeKind.Utc);
        var startOfDay = dietLog.Date;
        var endOfDay = DateTime.SpecifyKind(startOfDay.AddDays(1), DateTimeKind.Utc);

        var existing = await _dietLogRepository.FindOneAsync(d => 
            d.Date >= startOfDay && 
            d.Date < endOfDay && 
            (string.IsNullOrEmpty(profileId) || d.ProfileId == profileId));

        if (existing != null)
        {
            dietLog.Id = existing.Id;
            await _dietLogRepository.UpdateAsync(existing.Id!, dietLog);
        }
        else
        {
            await _dietLogRepository.CreateAsync(dietLog);
        }
        return dietLog;
    }
}

public class AddDietLogEntryCommandHandler : ICommandHandler<AddDietLogEntryCommand, DietLog>
{
    private readonly IMediatorBus _mediator;
    private readonly IUserContext _userContext;

    public AddDietLogEntryCommandHandler(IMediatorBus mediator, IUserContext userContext)
    {
        _mediator = mediator;
        _userContext = userContext;
    }

    public async Task<DietLog> HandleAsync(AddDietLogEntryCommand command, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var targetDate = DateTime.SpecifyKind(command.Date.Date, DateTimeKind.Utc);
        var log = await _mediator.QueryAsync(new GetDietLogByDateQuery(targetDate)) ?? new DietLog
        {
            Date = targetDate,
            ProfileId = profileId
        };
        log.AddEntry(command.Entry);
        return await _mediator.SendAsync(new UpsertDietLogCommand(log));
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
        var profileId = _userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(log.ProfileId) && log.ProfileId != profileId)
        {
            throw new Exceptions.ForbiddenException("error.accessDeniedNotYourProfile");
        }

        await _dietLogRepository.DeleteAsync(command.Id, cancellationToken);
    }
}
