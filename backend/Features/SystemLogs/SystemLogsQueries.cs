using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Repositories.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HomeSync.Api.Features.SystemLogs;

// --- Queries ---

public record GetSystemLogsQuery(
    string? Level,
    string? Source,
    string? Search,
    DateTime? From,
    DateTime? To,
    int Page,
    int PageSize
) : IQuery<(List<SystemLog> Logs, int TotalItems, int TotalPages)>;

public record GetDbStatsQuery : IQuery<object>;

public record GetDbCollectionsQuery : IQuery<List<string>>;

public record GetCollectionDataQuery(
    string CollectionName,
    int Page,
    int PageSize
) : IQuery<(List<JsonElement> Items, long TotalItems, int TotalPages)>;

// --- Handlers ---

public class GetSystemLogsQueryHandler : IQueryHandler<GetSystemLogsQuery, (List<SystemLog> Logs, int TotalItems, int TotalPages)>
{
    private readonly IRepository<SystemLog> _logsRepository;

    public GetSystemLogsQueryHandler(IRepository<SystemLog> logsRepository)
    {
        _logsRepository = logsRepository;
    }

    public async Task<(List<SystemLog> Logs, int TotalItems, int TotalPages)> HandleAsync(GetSystemLogsQuery query, CancellationToken cancellationToken = default)
    {
        DateTime? adjustedTo = query.To.HasValue ? query.To.Value.Date.AddDays(1).AddTicks(-1) : null;
        var spec = new HomeSync.Api.Repositories.Specifications.SystemLogSpecification(query.Level, query.Source, query.Search, query.From, adjustedTo);

        var allLogs = await _logsRepository.FindAsync(spec);
        var totalItems = allLogs.Count;
        var totalPages = (int)Math.Ceiling((double)totalItems / query.PageSize);

        var paginatedLogs = allLogs
            .OrderByDescending(l => l.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();

        return (paginatedLogs, totalItems, totalPages);
    }
}

public class GetDbStatsQueryHandler : IQueryHandler<GetDbStatsQuery, object>
{
    private readonly AppDbContext _context;

    public GetDbStatsQueryHandler(AppDbContext context)
    {
        _context = context;
    }

    public async Task<object> HandleAsync(GetDbStatsQuery query, CancellationToken cancellationToken = default)
    {
        try
        {
            long sizeBytes = 0;
            var connection = _context.Database.GetDbConnection();
            var wasOpen = connection.State == System.Data.ConnectionState.Open;
            if (!wasOpen)
            {
                await connection.OpenAsync(cancellationToken);
            }
            try
            {
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = "SELECT pg_database_size(current_database())";
                    var result = await cmd.ExecuteScalarAsync(cancellationToken);
                    sizeBytes = Convert.ToInt64(result);
                }
            }
            finally
            {
                if (!wasOpen)
                {
                    await connection.CloseAsync();
                }
            }

            var tables = _context.Model.GetEntityTypes()
                .Select(t => t.GetTableName())
                .Where(t => t != null)
                .Count();

            return new
            {
                dataSizeMb = Math.Round(sizeBytes / (1024.0 * 1024.0), 2),
                storageSizeMb = Math.Round(sizeBytes / (1024.0 * 1024.0), 2),
                indexSizeMb = 0.0,
                collectionsCount = tables,
                storageLimitMb = 512.0
            };
        }
        catch
        {
            return new
            {
                dataSizeMb = 0.1,
                storageSizeMb = 0.1,
                indexSizeMb = 0.0,
                collectionsCount = 10,
                storageLimitMb = 512.0,
                isFallback = true
            };
        }
    }
}

public class GetDbCollectionsQueryHandler : IQueryHandler<GetDbCollectionsQuery, List<string>>
{
    private readonly AppDbContext _context;

    public GetDbCollectionsQueryHandler(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<string>> HandleAsync(GetDbCollectionsQuery query, CancellationToken cancellationToken = default)
    {
        var tables = _context.Model.GetEntityTypes()
            .Select(t => t.GetTableName())
            .Where(t => t != null)
            .Cast<string>()
            .OrderBy(t => t)
            .ToList();
        return await Task.FromResult(tables);
    }
}

public class GetCollectionDataQueryHandler : IQueryHandler<GetCollectionDataQuery, (List<JsonElement> Items, long TotalItems, int TotalPages)>
{
    private readonly AppDbContext _context;

    public GetCollectionDataQueryHandler(AppDbContext context)
    {
        _context = context;
    }

    public async Task<(List<JsonElement> Items, long TotalItems, int TotalPages)> HandleAsync(GetCollectionDataQuery query, CancellationToken cancellationToken = default)
    {
        var validTables = _context.Model.GetEntityTypes()
            .Select(t => t.GetTableName())
            .Where(t => t != null)
            .Cast<string>()
            .ToList();

        if (!validTables.Contains(query.CollectionName))
        {
            throw new ArgumentException("Coleção/tabela inválida.");
        }

        var connection = _context.Database.GetDbConnection();
        var wasOpen = connection.State == System.Data.ConnectionState.Open;
        if (!wasOpen)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            long totalItems = 0;
            using (var countCmd = connection.CreateCommand())
            {
                countCmd.CommandText = $"SELECT COUNT(*) FROM \"{query.CollectionName}\"";
                var countResult = await countCmd.ExecuteScalarAsync(cancellationToken);
                totalItems = Convert.ToInt64(countResult);
            }

            var totalPages = (int)Math.Ceiling((double)totalItems / query.PageSize);
            var itemsList = new List<JsonElement>();

            using (var dataCmd = connection.CreateCommand())
            {
                dataCmd.CommandText = $"SELECT * FROM \"{query.CollectionName}\" LIMIT @limit OFFSET @offset";
                
                var limitParam = dataCmd.CreateParameter();
                limitParam.ParameterName = "@limit";
                limitParam.Value = query.PageSize;
                dataCmd.Parameters.Add(limitParam);

                var offsetParam = dataCmd.CreateParameter();
                offsetParam.ParameterName = "@offset";
                offsetParam.Value = (query.Page - 1) * query.PageSize;
                dataCmd.Parameters.Add(offsetParam);

                using (var reader = await dataCmd.ExecuteReaderAsync(cancellationToken))
                {
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        var rowDict = new Dictionary<string, object?>();
                        for (int i = 0; i < reader.FieldCount; i++)
                        {
                            var name = reader.GetName(i);
                            var val = reader.IsDBNull(i) ? null : reader.GetValue(i);
                            rowDict[name] = val;
                        }
                        
                        var json = JsonSerializer.Serialize(rowDict);
                        var elem = JsonSerializer.Deserialize<JsonElement>(json);
                        itemsList.Add(elem);
                    }
                }
            }

            return (itemsList, totalItems, totalPages);
        }
        finally
        {
            if (!wasOpen)
            {
                await connection.CloseAsync();
            }
        }
    }
}
