using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using HomeSync.Api.DTOs.Requests;
using Microsoft.AspNetCore.Http;

namespace HomeSync.Api.Services;

public interface ISystemLogService
{
    Task LogExceptionAsync(Exception exception, HttpContext context);
    
    Task LogClientErrorAsync(CreateClientLogDto request, string? userAgent, string? requestingUserId);
    
    Task<(List<SystemLog> Logs, int TotalItems, int TotalPages)> GetLogsAsync(
        string? level,
        string? source,
        string? search,
        DateTime? from,
        DateTime? to,
        int page,
        int pageSize);

    Task ClearLogsAsync();

    Task<object> GetDbStatsAsync();

    Task<List<string>> GetDbCollectionsAsync();

    Task<(List<System.Text.Json.JsonElement> Items, long TotalItems, int TotalPages)> GetCollectionDataAsync(
        string collectionName,
        int page,
        int pageSize);

    Task<object> ReportBugAsync(ReportBugRequestDto request);
}
