using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using MongoDB.Driver;

namespace HomeSync.Api.Services;

/// <summary>
/// Serviço para gerenciamento do diário de dieta no MongoDB.
/// </summary>
public class DietService : IDietService
{
    private readonly IRepository<DietLog> _dietLogRepository;
    private readonly IUserContext _userContext;

    public DietService(IRepository<DietLog> dietLogRepository, IUserContext userContext)
    {
        _dietLogRepository = dietLogRepository;
        _userContext = userContext;
    }

    /// <summary>Retorna o diário de dieta de um dia específico.</summary>
    public async Task<DietLog?> GetByDateAsync(DateTime date)
    {
        var profileId = _userContext.ActiveProfileId;
        var startOfDay = date.Date;
        var endOfDay = startOfDay.AddDays(1);
        var dateFilter = Builders<DietLog>.Filter.Gte(d => d.Date, startOfDay)
            & Builders<DietLog>.Filter.Lt(d => d.Date, endOfDay);
        var filter = !string.IsNullOrEmpty(profileId)
            ? dateFilter & Builders<DietLog>.Filter.Eq(d => d.ProfileId, profileId)
            : dateFilter;
        return await _dietLogRepository.FindOneAsync(filter);
    }

    /// <summary>Retorna todos os registros de dieta num intervalo de datas (para gráficos).</summary>
    public async Task<List<DietLog>> GetByDateRangeAsync(DateTime from, DateTime to)
    {
        var profileId = _userContext.ActiveProfileId;
        var rangeFilter = Builders<DietLog>.Filter.Gte(d => d.Date, from.Date)
            & Builders<DietLog>.Filter.Lte(d => d.Date, to.Date);
        var filter = !string.IsNullOrEmpty(profileId)
            ? rangeFilter & Builders<DietLog>.Filter.Eq(d => d.ProfileId, profileId)
            : rangeFilter;
        
        // Use custom queries via collection to get sorted items or just sort in code if needed.
        // Actually, we can fetch from FindAsync using the filter.
        var items = await _dietLogRepository.FindAsync(filter);
        return items.OrderBy(d => d.Date).ToList();
    }

    /// <summary>Cria ou atualiza o diário de dieta de um dia.</summary>
    public async Task<DietLog> UpsertAsync(DietLog dietLog)
    {
        var profileId = _userContext.ActiveProfileId;
        dietLog.ProfileId = profileId;
        var startOfDay = dietLog.Date.Date;
        var endOfDay = startOfDay.AddDays(1);
        var filter = Builders<DietLog>.Filter.Gte(d => d.Date, startOfDay)
            & Builders<DietLog>.Filter.Lt(d => d.Date, endOfDay);

        if (!string.IsNullOrEmpty(profileId))
            filter &= Builders<DietLog>.Filter.Eq(d => d.ProfileId, profileId);

        var existing = await _dietLogRepository.FindOneAsync(filter);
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

    /// <summary>Adiciona uma entrada ao diário de dieta de um dia (receita ou produto isolado).</summary>
    public async Task<DietLog> AddEntryAsync(DateTime date, DietEntry entry)
    {
        var profileId = _userContext.ActiveProfileId;
        var log = await GetByDateAsync(date) ?? new DietLog
        {
            Date = date.Date,
            ProfileId = profileId
        };
        log.Entries.Add(entry);
        return await UpsertAsync(log);
    }

    public async Task DeleteAsync(string id) =>
        await _dietLogRepository.DeleteAsync(id);
}
