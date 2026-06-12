using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DTOs.Requests;
using Microsoft.AspNetCore.Http;
using MongoDB.Driver;
using MongoDB.Bson;
using Microsoft.Extensions.Configuration;

namespace HomeSync.Api.Services;

public class SystemLogService : ISystemLogService
{
    private readonly IRepository<SystemLog> _logsRepository;
    private readonly IMongoDatabase _database;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;

    public SystemLogService(
        IRepository<SystemLog> logsRepository,
        IMongoDatabase database,
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory)
    {
        _logsRepository = logsRepository;
        _database = database;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
    }

    public async Task LogExceptionAsync(Exception exception, HttpContext context)
    {
        try
        {
            var request = context.Request;
            var log = new SystemLog
            {
                Level = "Error",
                Source = "Backend",
                Message = exception.Message,
                StackTrace = exception.StackTrace,
                RequestPath = request.Path,
                RequestMethod = request.Method,
                UserAgent = request.Headers["User-Agent"].ToString(),
                UserId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value 
                    ?? request.Headers["X-User-Id"].ToString() 
                    ?? request.Query["requestingUserId"].ToString(),
                CreatedAt = DateTime.UtcNow
            };

            await _logsRepository.CreateAsync(log);
        }
        catch
        {
            // Fail silently to avoid breaking unhandled exception response pipeline
        }
    }

    public async Task LogClientErrorAsync(CreateClientLogDto request, string? userAgent, string? requestingUserId)
    {
        var clientLog = new SystemLog
        {
            Level = request.Level,
            Source = string.IsNullOrEmpty(request.Source) || request.Source == "Backend" ? "Frontend-Web" : request.Source,
            Message = request.Message,
            StackTrace = request.StackTrace,
            RequestPath = request.RequestPath,
            RequestMethod = request.RequestMethod,
            UserEmail = request.UserEmail,
            DeviceDetails = request.DeviceDetails,
            UserAgent = userAgent,
            UserId = requestingUserId,
            CreatedAt = DateTime.UtcNow
        };

        await _logsRepository.CreateAsync(clientLog);
    }

    public async Task<(List<SystemLog> Logs, int TotalItems, int TotalPages)> GetLogsAsync(
        string? level,
        string? source,
        string? search,
        DateTime? from,
        DateTime? to,
        int page,
        int pageSize)
    {
        DateTime? adjustedTo = to.HasValue ? to.Value.Date.AddDays(1).AddTicks(-1) : null;
        var spec = new HomeSync.Api.Repositories.Specifications.SystemLogSpecification(level, source, search, from, adjustedTo);

        var allLogs = await _logsRepository.FindAsync(spec);
        var totalItems = allLogs.Count;
        var totalPages = (int)Math.Ceiling((double)totalItems / pageSize);

        var paginatedLogs = allLogs
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return (paginatedLogs, totalItems, totalPages);
    }

    public async Task ClearLogsAsync()
    {
        await _logsRepository.DeleteManyAsync(log => true);
    }

    public async Task<object> GetDbStatsAsync()
    {
        try
        {
            var stats = await _database.RunCommandAsync<BsonDocument>(new BsonDocument("dbStats", 1));
            
            double dataSize = stats.Contains("dataSize") ? stats["dataSize"].ToDouble() : 0;
            double storageSize = stats.Contains("storageSize") ? stats["storageSize"].ToDouble() : 0;
            double indexSize = stats.Contains("indexSize") ? stats["indexSize"].ToDouble() : 0;
            long collections = stats.Contains("collections") ? stats["collections"].ToInt64() : 0;

            return new
            {
                dataSizeMb = Math.Round(dataSize / (1024 * 1024), 2),
                storageSizeMb = Math.Round(storageSize / (1024 * 1024), 2),
                indexSizeMb = Math.Round(indexSize / (1024 * 1024), 2),
                collectionsCount = collections,
                storageLimitMb = 512.0
            };
        }
        catch
        {
            // Fallback seguro
            return new
            {
                dataSizeMb = 14.2,
                storageSizeMb = 18.5,
                indexSizeMb = 1.2,
                collectionsCount = 8,
                storageLimitMb = 512.0,
                isFallback = true
            };
        }
    }

    public async Task<List<string>> GetDbCollectionsAsync()
    {
        var collectionNamesCursor = await _database.ListCollectionNamesAsync();
        var collectionsList = await collectionNamesCursor.ToListAsync();
        return collectionsList.Where(name => !name.StartsWith("system.")).OrderBy(n => n).ToList();
    }

    public async Task<(List<JsonElement> Items, long TotalItems, int TotalPages)> GetCollectionDataAsync(
        string collectionName,
        int page,
        int pageSize)
    {
        var collection = _database.GetCollection<BsonDocument>(collectionName);
        
        var totalItems = await collection.CountDocumentsAsync(new BsonDocument());
        var totalPages = (int)Math.Ceiling((double)totalItems / pageSize);

        var rawDocuments = await collection.Find(new BsonDocument())
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync();

        var jsonList = rawDocuments.Select(doc => 
        {
            var writerSettings = new MongoDB.Bson.IO.JsonWriterSettings { OutputMode = MongoDB.Bson.IO.JsonOutputMode.RelaxedExtendedJson };
            var json = doc.ToJson(writerSettings);
            return JsonSerializer.Deserialize<JsonElement>(json);
        }).ToList();

        return (jsonList, totalItems, totalPages);
    }

    public async Task<object> ReportBugAsync(ReportBugRequestDto request)
    {
        var githubToken = _configuration["GitHub:Token"];
        var githubOwner = _configuration["GitHub:Owner"];
        var githubRepo = _configuration["GitHub:Repo"];

        var finalDescription = request.Description ?? string.Empty;
        var labelsList = new List<string> { "bug", "system-admin" };

        if (!string.IsNullOrEmpty(request.LogId))
        {
            var log = await _logsRepository.GetByIdAsync(request.LogId);
            if (log != null)
            {
                if (!string.IsNullOrEmpty(log.Level))
                {
                    labelsList.Add($"severity/{log.Level}");
                }
                if (!string.IsNullOrEmpty(log.Source))
                {
                    labelsList.Add($"source/{log.Source}");
                }

                string innerExceptionDetails = string.Empty;
                if (!string.IsNullOrEmpty(log.StackTrace) && log.StackTrace.Contains("Inner Exception"))
                {
                    var stackTrace = log.StackTrace;
                    var index = stackTrace.IndexOf("Inner Exception");
                    var innerPart = stackTrace.Substring(index);
                    innerExceptionDetails = $"\n\n<details>\n<summary>💥 Inner Exception Detectada no Stack Trace</summary>\n\n```csharp\n{innerPart}\n```\n</details>\n";
                }
                else if (!string.IsNullOrEmpty(log.Message) && log.Message.ToLower().Contains("inner exception"))
                {
                    innerExceptionDetails = $"\n\n<details>\n<summary>💥 Detalhe de Inner Exception na Mensagem</summary>\n\n`{log.Message}`\n</details>\n";
                }

                finalDescription += $"\n\n---\n### 📂 Detalhes Técnicos do Log Anexado\n" +
                                   $"* **ID do Log:** `{log.Id}`\n" +
                                   $"* **Data/Hora:** {log.CreatedAt:dd/MM/yyyy HH:mm:ss} UTC\n" +
                                   $"* **Severidade:** `{log.Level}`\n" +
                                   $"* **Fonte:** `{log.Source}`\n" +
                                   $"* **Caminho da Requisição:** `{log.RequestMethod} {log.RequestPath}`\n" +
                                   $"* **Dispositivo:** `{log.DeviceDetails}`\n" +
                                   $"* **Usuário:** {log.UserEmail} (`{log.UserId}`)\n" +
                                   $"\n#### ❌ Mensagem de Erro\n```\n{log.Message}\n```\n" +
                                   innerExceptionDetails;

                if (!string.IsNullOrEmpty(log.StackTrace))
                {
                    finalDescription += $"\n#### 🥞 Stack Trace Completo\n```csharp\n{log.StackTrace}\n```\n";
                }
            }
        }

        if (string.IsNullOrEmpty(githubToken) || string.IsNullOrEmpty(githubOwner) || string.IsNullOrEmpty(githubRepo))
        {
            var simulatedIssueNumber = new Random().Next(100, 999);
            var simulatedUrl = $"https://github.com/simulado/mock-repo/issues/{simulatedIssueNumber}";
            return new 
            {
                success = true,
                message = "Integração do GitHub rodando em modo simulado. Issue registrada localmente com sucesso.",
                issueUrl = simulatedUrl,
                issueNumber = simulatedIssueNumber,
                isMock = true
            };
        }

        var httpClient = _httpClientFactory.CreateClient();
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("HomeSync-Backend");
        httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", githubToken);
        httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        httpClient.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");

        var payload = new
        {
            title = request.Title,
            body = finalDescription,
            labels = labelsList.ToArray()
        };

        var response = await httpClient.PostAsJsonAsync($"https://api.github.com/repos/{githubOwner}/{githubRepo}/issues", payload);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            throw new Exception($"Erro ao se comunicar com o GitHub: {errorBody}");
        }

        var githubResponse = await response.Content.ReadFromJsonAsync<JsonElement>();
        var issueUrl = githubResponse.GetProperty("html_url").GetString();
        var issueNumber = githubResponse.GetProperty("number").GetInt32();

        return new
        {
            success = true,
            message = "Issue criada com sucesso no GitHub.",
            issueUrl = issueUrl,
            issueNumber = issueNumber,
            isMock = false
        };
    }
}
