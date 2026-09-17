using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Diet.Services;

/// <summary>
/// Persiste (upsert por dia) um <see cref="DietLog"/> do perfil ativo. Extraído do
/// <c>UpsertDietLogCommandHandler</c> (R17-B4) para que o <c>AddDietLogEntryCommandHandler</c>
/// grave DIRETAMENTE no mesmo escopo/UoW, em vez de despachar <c>UpsertDietLogCommand</c>
/// pelo <c>MediatorBus</c> (que abriria sub-transação aninhada).
/// </summary>
public interface IDietLogWriter
{
    Task<DietLog> UpsertAsync(DietLog dietLog, CancellationToken cancellationToken = default);
}

public class DietLogWriter : IDietLogWriter
{
    private readonly IDietLogRepository _dietLogRepository;
    private readonly IUserContext _userContext;

    public DietLogWriter(IDietLogRepository dietLogRepository, IUserContext userContext)
    {
        _dietLogRepository = dietLogRepository;
        _userContext = userContext;
    }

    public async Task<DietLog> UpsertAsync(DietLog dietLog, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.GetRequiredActiveProfileId();
        // R21-B7/T4: fail-CLOSED — perfil vazio nunca deve casar/sobrescrever o diário de outro
        // perfil (alinhado ao DeleteDietLogCommandHandler). Requisição autenticada sempre tem
        // ActiveProfileId (cai em UserId), então isto só barra chamada anômala sem contexto.
        if (string.IsNullOrEmpty(profileId))
        {
            throw new Exceptions.ForbiddenException("error.accessDeniedNotYourProfile");
        }

        dietLog.ProfileId = profileId;
        dietLog.Date = DateTime.SpecifyKind(dietLog.Date.Date, DateTimeKind.Utc);
        var startOfDay = dietLog.Date;
        var endOfDay = DateTime.SpecifyKind(startOfDay.AddDays(1), DateTimeKind.Utc);

        var existing = await _dietLogRepository.FindOneAsync(d =>
            d.Date >= startOfDay &&
            d.Date < endOfDay &&
            d.ProfileId == profileId);

        if (existing != null)
        {
            dietLog.Id = existing.Id;
            _dietLogRepository.Update(existing.Id!, dietLog);
        }
        else
        {
            await _dietLogRepository.CreateAsync(dietLog);
        }
        return dietLog;
    }
}
