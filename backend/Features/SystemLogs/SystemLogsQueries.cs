using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Net.Http;
using System.Net.Http.Json;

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

public record GetDbTablesQuery : IQuery<List<string>>;

public record GetGitHubIssuesQuery : IQuery<object>;

public record GetGitHubIssueTimelineQuery(int IssueNumber) : IQuery<object>;

public record GetGitHubIssueCommentsQuery(int IssueNumber) : IQuery<object>;

public record GetTableDataQuery(
    string TableName,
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
        int safePageSize = Math.Clamp(query.PageSize, 1, 1000);
        int safePage = Math.Max(query.Page, 1);

        DateTime? adjustedTo = query.To.HasValue ? query.To.Value.Date.AddDays(1).AddTicks(-1) : null;
        var spec = new HomeSync.Api.Repositories.Specifications.SystemLogSpecification(
            query.Level, query.Source, query.Search, query.From, adjustedTo,
            (safePage - 1) * safePageSize, safePageSize);

        var totalItems = await _logsRepository.CountAsync(spec);
        var totalPages = (int)Math.Ceiling((double)totalItems / safePageSize);

        var paginatedLogs = await _logsRepository.FindAsync(spec);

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
            long dataSizeBytes = 0;
            long indexSizeBytes = 0;
            int activeConnections = 1;

            var connection = _context.Database.GetDbConnection();
            var wasOpen = connection.State == System.Data.ConnectionState.Open;
            if (!wasOpen)
            {
                await connection.OpenAsync(cancellationToken);
            }
            try
            {
                try
                {
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.CommandText = "SELECT pg_database_size(current_database())";
                        var result = await cmd.ExecuteScalarAsync(cancellationToken);
                        sizeBytes = Convert.ToInt64(result);
                    }
                }
                catch { /* Ignore */ }

                try
                {
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.CommandText = @"
                            SELECT COALESCE(sum(pg_relation_size(c.oid)), 0) 
                            FROM pg_class c 
                            JOIN pg_namespace n ON n.oid = c.relnamespace 
                            WHERE c.relkind = 'r' AND n.nspname = 'public'";
                        var result = await cmd.ExecuteScalarAsync(cancellationToken);
                        dataSizeBytes = Convert.ToInt64(result);
                    }
                }
                catch { /* Ignore */ }

                try
                {
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.CommandText = @"
                            SELECT COALESCE(sum(pg_relation_size(c.oid)), 0) 
                            FROM pg_class c 
                            JOIN pg_namespace n ON n.oid = c.relnamespace 
                            WHERE c.relkind = 'i' AND n.nspname = 'public'";
                        var result = await cmd.ExecuteScalarAsync(cancellationToken);
                        indexSizeBytes = Convert.ToInt64(result);
                    }
                }
                catch { /* Ignore */ }

                try
                {
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.CommandText = "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database()";
                        var result = await cmd.ExecuteScalarAsync(cancellationToken);
                        activeConnections = Convert.ToInt32(result);
                    }
                }
                catch { /* Ignore */ }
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

            var usersCount = await _context.Users.CountAsync(cancellationToken);
            var familiesCount = await _context.Families.CountAsync(cancellationToken);
            var recipesCount = await _context.Recipes.CountAsync(cancellationToken);
            var pantryCount = await _context.PantryItems.CountAsync(cancellationToken);
            var shoppingCount = await _context.ShoppingItems.CountAsync(cancellationToken);
            var logsCount = await _context.SystemLogs.CountAsync(cancellationToken);
            var mealPlansCount = await _context.MealPlans.CountAsync(cancellationToken);
            var dietLogsCount = await _context.DietLogs.CountAsync(cancellationToken);
            var userProfilesCount = await _context.UserProfiles.CountAsync(cancellationToken);
            var ingredientesBasesCount = await _context.BaseIngredients.CountAsync(cancellationToken);
            var produtosComerciaisCount = await _context.CommercialProducts.CountAsync(cancellationToken);

            return new
            {
                dataSizeMb = Math.Round(dataSizeBytes / (1024.0 * 1024.0), 2),
                storageSizeMb = Math.Round(sizeBytes / (1024.0 * 1024.0), 2),
                indexSizeMb = Math.Round(indexSizeBytes / (1024.0 * 1024.0), 2),
                tablesCount = tables,
                storageLimitMb = 512.0,
                usersCount,
                familiesCount,
                recipesCount,
                pantryCount,
                shoppingCount,
                logsCount,
                mealPlansCount,
                dietLogsCount,
                userProfilesCount,
                ingredientesBasesCount,
                produtosComerciaisCount,
                activeConnectionsCount = activeConnections
            };
        }
        catch
        {
            return new
            {
                dataSizeMb = 0.1,
                storageSizeMb = 0.1,
                indexSizeMb = 0.0,
                tablesCount = 10,
                storageLimitMb = 512.0,
                usersCount = 0,
                familiesCount = 0,
                recipesCount = 0,
                pantryCount = 0,
                shoppingCount = 0,
                logsCount = 0,
                mealPlansCount = 0,
                dietLogsCount = 0,
                userProfilesCount = 0,
                ingredientesBasesCount = 0,
                produtosComerciaisCount = 0,
                activeConnectionsCount = 1,
                isFallback = true
            };
        }
    }
}

public class GetDbTablesQueryHandler : IQueryHandler<GetDbTablesQuery, List<string>>
{
    private readonly AppDbContext _context;

    public GetDbTablesQueryHandler(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<string>> HandleAsync(GetDbTablesQuery query, CancellationToken cancellationToken = default)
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

public class GetTableDataQueryHandler : IQueryHandler<GetTableDataQuery, (List<JsonElement> Items, long TotalItems, int TotalPages)>
{
    private readonly AppDbContext _context;

    public GetTableDataQueryHandler(AppDbContext context)
    {
        _context = context;
    }

    private static string? TryGetStringValue(Dictionary<string, object?> dict, params string[] candidateKeys)
    {
        foreach (var k in candidateKeys)
        {
            if (dict.TryGetValue(k, out var val) && val != null)
            {
                return val.ToString();
            }
        }
        return null;
    }

    public async Task<(List<JsonElement> Items, long TotalItems, int TotalPages)> HandleAsync(GetTableDataQuery query, CancellationToken cancellationToken = default)
    {
        int safePageSize = Math.Clamp(query.PageSize, 1, 1000);
        int safePage = Math.Max(query.Page, 1);

        var validTables = _context.Model.GetEntityTypes()
            .Select(t => t.GetTableName())
            .Where(t => t != null)
            .Cast<string>()
            .ToList();

        if (!validTables.Contains(query.TableName))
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
                countCmd.CommandText = $"SELECT COUNT(*) FROM \"{query.TableName}\"";
                var countResult = await countCmd.ExecuteScalarAsync(cancellationToken);
                totalItems = Convert.ToInt64(countResult);
            }

            var totalPages = (int)Math.Ceiling((double)totalItems / safePageSize);
            var itemsList = new List<JsonElement>();
            var rawRows = new List<Dictionary<string, object?>>();

            using (var dataCmd = connection.CreateCommand())
            {
                dataCmd.CommandText = $"SELECT * FROM \"{query.TableName}\" LIMIT @limit OFFSET @offset";
                
                var limitParam = dataCmd.CreateParameter();
                limitParam.ParameterName = "@limit";
                limitParam.Value = safePageSize;
                dataCmd.Parameters.Add(limitParam);

                var offsetParam = dataCmd.CreateParameter();
                offsetParam.ParameterName = "@offset";
                offsetParam.Value = (safePage - 1) * safePageSize;
                dataCmd.Parameters.Add(offsetParam);

                using (var reader = await dataCmd.ExecuteReaderAsync(cancellationToken))
                {
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        var rowDict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < reader.FieldCount; i++)
                        {
                            var name = reader.GetName(i);
                            var val = reader.IsDBNull(i) ? null : reader.GetValue(i);
                            rowDict[name] = val;
                        }
                        rawRows.Add(rowDict);
                    }
                }
            }

            var familyIds = new HashSet<string>();
            var profileIds = new HashSet<string>();
            var userIds = new HashSet<string>();
            var baseIngredientIds = new HashSet<int>();

            foreach (var row in rawRows)
            {
                var fVal = TryGetStringValue(row, "FamilyId", "family_id");
                if (fVal != null) familyIds.Add(fVal);

                var pVal = TryGetStringValue(row, "ProfileId", "profile_id");
                if (pVal != null) profileIds.Add(pVal);

                var uVal = TryGetStringValue(row, "UserId", "user_id");
                if (uVal != null) userIds.Add(uVal);

                var biVal = TryGetStringValue(row, "BaseIngredientId", "base_ingredient_id");
                if (biVal != null && int.TryParse(biVal, out var biId))
                    baseIngredientIds.Add(biId);
            }

            var familyMap = new Dictionary<string, string>();
            if (familyIds.Count > 0)
            {
                var resolved = await _context.Families
                    .Where(f => familyIds.Contains(f.Id!))
                    .Select(f => new { f.Id, f.Name })
                    .ToListAsync(cancellationToken);
                foreach (var f in resolved)
                {
                    if (f.Id != null) familyMap[f.Id] = f.Name;
                }
            }

            var profileMap = new Dictionary<string, string>();
            if (profileIds.Count > 0)
            {
                var resolved = await _context.UserProfiles
                    .Where(p => profileIds.Contains(p.Id!))
                    .Select(p => new { p.Id, p.Name })
                    .ToListAsync(cancellationToken);
                foreach (var p in resolved)
                {
                    if (p.Id != null) profileMap[p.Id] = p.Name;
                }
            }

            var userMap = new Dictionary<string, string>();
            if (userIds.Count > 0)
            {
                var resolved = await _context.Users
                    .Where(u => userIds.Contains(u.Id!))
                    .Select(u => new { u.Id, u.Name })
                    .ToListAsync(cancellationToken);
                foreach (var u in resolved)
                {
                    if (u.Id != null) userMap[u.Id] = u.Name;
                }
            }

            var baseIngredientMap = new Dictionary<int, string>();
            if (baseIngredientIds.Count > 0)
            {
                var resolved = await _context.BaseIngredients
                    .Where(bi => baseIngredientIds.Contains(bi.Id))
                    .Select(bi => new { bi.Id, bi.Name })
                    .ToListAsync(cancellationToken);
                foreach (var bi in resolved)
                {
                    baseIngredientMap[bi.Id] = bi.Name;
                }
            }

            foreach (var row in rawRows)
            {
                var fId = TryGetStringValue(row, "FamilyId", "family_id");
                if (fId != null)
                {
                    familyMap.TryGetValue(fId, out var fName);
                    row["Family"] = new { Id = fId, Name = fName ?? "Desconhecido" };
                }

                var pId = TryGetStringValue(row, "ProfileId", "profile_id");
                if (pId != null)
                {
                    profileMap.TryGetValue(pId, out var pName);
                    row["Profile"] = new { Id = pId, Name = pName ?? "Desconhecido" };
                }

                var uId = TryGetStringValue(row, "UserId", "user_id");
                if (uId != null)
                {
                    userMap.TryGetValue(uId, out var uName);
                    row["User"] = new { Id = uId, Name = uName ?? "Desconhecido" };
                }

                var biVal = TryGetStringValue(row, "BaseIngredientId", "base_ingredient_id");
                if (biVal != null && int.TryParse(biVal, out var biId))
                {
                    baseIngredientMap.TryGetValue(biId, out var biName);
                    row["BaseIngredient"] = new { Id = biId, Name = biName ?? "Desconhecido" };
                }

                // Mascarar campos sensíveis
                var keysToMask = new[] { "PasswordHash", "TwoFactorSecret", "password_hash", "two_factor_secret" };
                foreach (var key in keysToMask)
                {
                    if (row.ContainsKey(key) && row[key] != null)
                    {
                        row[key] = "[PROTEGIDO]";
                    }
                }

                var json = JsonSerializer.Serialize(row);
                var elem = JsonSerializer.Deserialize<JsonElement>(json);
                itemsList.Add(elem);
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

public class GetGitHubIssuesQueryHandler : IQueryHandler<GetGitHubIssuesQuery, object>
{
    private readonly IConfiguration _configuration;

    public GetGitHubIssuesQueryHandler(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task<object> HandleAsync(GetGitHubIssuesQuery query, CancellationToken cancellationToken = default)
    {
        var githubToken = _configuration["GitHub:Token"];
        var githubOwner = _configuration["GitHub:Owner"];
        var githubRepo = _configuration["GitHub:Repo"];

        if (string.IsNullOrEmpty(githubToken) || string.IsNullOrEmpty(githubOwner) || string.IsNullOrEmpty(githubRepo))
        {
            return new List<object>
            {
                new {
                    number = 1,
                    title = "Erro de WebSocket no SignalR",
                    state = "open",
                    created_at = DateTime.UtcNow.AddHours(-2).ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    body = "O cliente não consegue conectar ao hub de sincronização devido a cabeçalhos ausentes no Nginx.",
                    html_url = "https://github.com/simulado/mock-repo/issues/1",
                    labels = new List<object> { new { name = "bug", color = "d73a4a" } },
                    assignee = new { login = "luiz_dev", avatar_url = "https://github.com/identicons/luiz.png" },
                    comments = 2
                },
                new {
                    number = 2,
                    title = "Autocomplete de produtos desalinhado",
                    state = "closed",
                    created_at = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    body = "O dropdown de autocomplete está empurrando itens de forma desordenada e com bolinhas de lista.",
                    html_url = "https://github.com/simulado/mock-repo/issues/2",
                    labels = new List<object> { new { name = "ui-ux", color = "0075ca" } },
                    assignee = new { login = "luiz_dev", avatar_url = "https://github.com/identicons/luiz.png" },
                    comments = 5
                }
            };
        }

        using var httpClient = new HttpClient();
        httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", githubToken);
        httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        httpClient.DefaultRequestHeaders.Add("User-Agent", "HomeSync-Api");
        httpClient.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");

        var response = await httpClient.GetAsync($"https://api.github.com/repos/{githubOwner}/{githubRepo}/issues?state=all&per_page=100", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new Exception($"Erro ao buscar issues no GitHub: {err}");
        }

        return await response.Content.ReadFromJsonAsync<object>(cancellationToken: cancellationToken) ?? new List<object>();
    }
}

public class GetGitHubIssueTimelineQueryHandler : IQueryHandler<GetGitHubIssueTimelineQuery, object>
{
    private readonly IConfiguration _configuration;

    public GetGitHubIssueTimelineQueryHandler(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task<object> HandleAsync(GetGitHubIssueTimelineQuery query, CancellationToken cancellationToken = default)
    {
        var githubToken = _configuration["GitHub:Token"];
        var githubOwner = _configuration["GitHub:Owner"];
        var githubRepo = _configuration["GitHub:Repo"];

        if (string.IsNullOrEmpty(githubToken) || string.IsNullOrEmpty(githubOwner) || string.IsNullOrEmpty(githubRepo))
        {
            if (query.IssueNumber == 1)
            {
                return new List<object>
                {
                    new {
                        @event = "referenced",
                        actor = new { login = "luiz_dev", avatar_url = "https://github.com/identicons/luiz.png" },
                        created_at = DateTime.UtcNow.AddHours(-1).ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        commit_id = "f6a8e3d2",
                        commit_url = "https://github.com/simulado/mock-repo/commit/f6a8e3d2",
                        message = "fix: add connection upgrading headers in nginx config for signalr"
                    }
                };
            }
            return new List<object>();
        }

        using var httpClient = new HttpClient();
        httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", githubToken);
        httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        httpClient.DefaultRequestHeaders.Add("User-Agent", "HomeSync-Api");
        httpClient.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");

        var response = await httpClient.GetAsync($"https://api.github.com/repos/{githubOwner}/{githubRepo}/issues/{query.IssueNumber}/timeline", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new Exception($"Erro ao buscar timeline da issue no GitHub: {err}");
        }

        return await response.Content.ReadFromJsonAsync<object>(cancellationToken: cancellationToken) ?? new List<object>();
    }
}

public class GetGitHubIssueCommentsQueryHandler : IQueryHandler<GetGitHubIssueCommentsQuery, object>
{
    private readonly IConfiguration _configuration;

    public GetGitHubIssueCommentsQueryHandler(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task<object> HandleAsync(GetGitHubIssueCommentsQuery query, CancellationToken cancellationToken = default)
    {
        var githubToken = _configuration["GitHub:Token"];
        var githubOwner = _configuration["GitHub:Owner"];
        var githubRepo = _configuration["GitHub:Repo"];

        if (string.IsNullOrEmpty(githubToken) || string.IsNullOrEmpty(githubOwner) || string.IsNullOrEmpty(githubRepo))
        {
            return new List<object>
            {
                new {
                    id = 1,
                    body = "Verifiquei que este erro ocorre porque o cabeçalho Upgrade: websocket não é encaminhado corretamente no Nginx.",
                    user = new { login = "luiz_dev", avatar_url = "https://github.com/identicons/luiz.png" },
                    created_at = DateTime.UtcNow.AddHours(-1.5).ToString("yyyy-MM-ddTHH:mm:ssZ")
                },
                new {
                    id = 2,
                    body = "Corrigido no nginx.conf adicionando os cabeçalhos de proxy do websocket. Sincronização SignalR funcionando!",
                    user = new { login = "luiz_dev", avatar_url = "https://github.com/identicons/luiz.png" },
                    created_at = DateTime.UtcNow.AddHours(-1).ToString("yyyy-MM-ddTHH:mm:ssZ")
                }
            };
        }

        using var httpClient = new HttpClient();
        httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", githubToken);
        httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        httpClient.DefaultRequestHeaders.Add("User-Agent", "HomeSync-Api");
        httpClient.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");

        var response = await httpClient.GetAsync($"https://api.github.com/repos/{githubOwner}/{githubRepo}/issues/{query.IssueNumber}/comments", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new Exception($"Erro ao buscar comentários da issue no GitHub: {err}");
        }

        return await response.Content.ReadFromJsonAsync<object>(cancellationToken: cancellationToken) ?? new List<object>();
    }
}

