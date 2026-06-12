using HomeSync.Api.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HomeSync.Api.Services;

public interface IDietService
{
    Task<DietLog?> GetByDateAsync(DateTime date);
    Task<List<DietLog>> GetByDateRangeAsync(DateTime from, DateTime to);
    Task<DietLog> UpsertAsync(DietLog dietLog);
    Task<DietLog> AddEntryAsync(DateTime date, DietEntry entry);
    Task DeleteAsync(string id);
}
