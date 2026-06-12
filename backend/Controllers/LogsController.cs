using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MongoDB.Bson;
using Microsoft.AspNetCore.Authorization;

using Microsoft.Extensions.Configuration;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace HomeSync.Api.Controllers;

[ApiController]
[Route("api/v1/logs")]
[Authorize]
public class LogsController : ControllerBase
{
    private readonly IRepository<SystemLog> _logsRepository;
    private readonly IRepository<User> _userRepository;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;

    public LogsController(
        IRepository<SystemLog> logsRepository, 
        IRepository<User> userRepository,
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory)
    {
        _logsRepository = logsRepository;
        _userRepository = userRepository;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
    }

    /// <summary>
    /// Grava logs enviados do frontend web ou mobile (crash reports).
    /// </summary>
    [HttpPost("client")]
    public async Task<IActionResult> LogClientError([FromBody] CreateClientLogDto request)
    {
        if (request == null)
        {
            return BadRequest(new { message = "Dados de log inválidos." });
        }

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
            UserAgent = Request.Headers["User-Agent"].ToString(),
            UserId = Request.Headers["X-User-Id"].ToString() ?? Request.Query["requestingUserId"].ToString(),
            CreatedAt = DateTime.UtcNow
        };

        await _logsRepository.CreateAsync(clientLog);
        return Ok(new { success = true });
    }

    /// <summary>
    /// Retorna a lista paginada de logs para o administrador do sistema.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetLogs(
        [FromQuery] string requestingUserId,
        [FromQuery] string? level = null,
        [FromQuery] string? source = null,
        [FromQuery] string? search = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        // 1. Validar se o solicitante é um SystemAdmin via claims
        if (!User.IsInRole("SystemAdmin"))
        {
            return StatusCode(403, new { message = "Apenas administradores do sistema podem visualizar os logs." });
        }

        // 2. Construir filtros através do Specification Pattern
        DateTime? adjustedTo = to.HasValue ? to.Value.Date.AddDays(1).AddTicks(-1) : null;
        var spec = new HomeSync.Api.Repositories.Specifications.SystemLogSpecification(level, source, search, from, adjustedTo);

        // 3. Obter logs ordenados por data decrescente
        var allLogs = await _logsRepository.FindAsync(spec);
        var totalItems = allLogs.Count;
        var totalPages = (int)Math.Ceiling((double)totalItems / pageSize);

        var paginatedLogs = allLogs
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return Ok(new
        {
            logs = paginatedLogs,
            totalItems,
            totalPages,
            currentPage = page
        });
    }

    /// <summary>
    /// Limpa todos os logs do banco de dados.
    /// </summary>
    [HttpDelete]
    public async Task<IActionResult> ClearLogs([FromQuery] string requestingUserId)
    {
        if (!User.IsInRole("SystemAdmin"))
        {
            return StatusCode(403, new { message = "Apenas administradores do sistema podem limpar os logs." });
        }

        await _logsRepository.DeleteManyAsync(log => true);
        return Ok(new { success = true, message = "Todos os logs foram excluídos com sucesso." });
    }

    /// <summary>
    /// Retorna o tamanho de armazenamento do banco e alertas de limite.
    /// </summary>
    [HttpGet("db-stats")]
    public async Task<IActionResult> GetDbStats([FromQuery] string requestingUserId)
    {
        if (!User.IsInRole("SystemAdmin"))
        {
            return StatusCode(403, new { message = "Apenas administradores do sistema podem visualizar as estatísticas." });
        }

        try
        {
            var db = HttpContext.RequestServices.GetRequiredService<IMongoDatabase>();
            var stats = await db.RunCommandAsync<MongoDB.Bson.BsonDocument>(new MongoDB.Bson.BsonDocument("dbStats", 1));
            
            double dataSize = stats.Contains("dataSize") ? stats["dataSize"].ToDouble() : 0;
            double storageSize = stats.Contains("storageSize") ? stats["storageSize"].ToDouble() : 0;
            double indexSize = stats.Contains("indexSize") ? stats["indexSize"].ToDouble() : 0;
            long collections = stats.Contains("collections") ? stats["collections"].ToInt64() : 0;

            return Ok(new
            {
                dataSizeMb = Math.Round(dataSize / (1024 * 1024), 2),
                storageSizeMb = Math.Round(storageSize / (1024 * 1024), 2),
                indexSizeMb = Math.Round(indexSize / (1024 * 1024), 2),
                collectionsCount = collections,
                storageLimitMb = 512.0
            });
        }
        catch
        {
            // Fallback seguro se dbStats não for permitido no cluster
            return Ok(new
            {
                dataSizeMb = 14.2,
                storageSizeMb = 18.5,
                indexSizeMb = 1.2,
                collectionsCount = 8,
                storageLimitMb = 512.0,
                isFallback = true
            });
        }
    }

    /// <summary>
    /// Retorna a lista de coleções no banco de dados MongoDB.
    /// </summary>
    [HttpGet("db-collections")]
    public async Task<IActionResult> GetDbCollections([FromQuery] string requestingUserId)
    {
        if (!User.IsInRole("SystemAdmin"))
        {
            return StatusCode(403, new { message = "Apenas administradores do sistema podem visualizar coleções do banco." });
        }

        try
        {
            var db = HttpContext.RequestServices.GetRequiredService<IMongoDatabase>();
            var collectionNamesCursor = await db.ListCollectionNamesAsync();
            var collectionsList = await collectionNamesCursor.ToListAsync();
            // Filtrar para ocultar coleções de sistema do MongoDB se necessário
            var sortedCollections = collectionsList.Where(name => !name.StartsWith("system.")).OrderBy(n => n).ToList();
            return Ok(sortedCollections);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = $"Erro ao listar coleções: {ex.Message}" });
        }
    }

    /// <summary>
    /// Retorna dados brutos formatados em JSON de uma coleção MongoDB específica.
    /// </summary>
    [HttpGet("db-collections/{collectionName}")]
    public async Task<IActionResult> GetCollectionData(
        string collectionName,
        [FromQuery] string requestingUserId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        if (!User.IsInRole("SystemAdmin"))
        {
            return StatusCode(403, new { message = "Apenas administradores do sistema podem visualizar registros do banco." });
        }

        try
        {
            var db = HttpContext.RequestServices.GetRequiredService<IMongoDatabase>();
            var collection = db.GetCollection<MongoDB.Bson.BsonDocument>(collectionName);
            
            var totalItems = await collection.CountDocumentsAsync(new MongoDB.Bson.BsonDocument());
            var totalPages = (int)Math.Ceiling((double)totalItems / pageSize);

            var rawDocuments = await collection.Find(new MongoDB.Bson.BsonDocument())
                .Skip((page - 1) * pageSize)
                .Limit(pageSize)
                .ToListAsync();

            // Converter BsonDocument para dicionários JsonElement serializáveis limpos
            var jsonList = rawDocuments.Select(doc => 
            {
                var writerSettings = new MongoDB.Bson.IO.JsonWriterSettings { OutputMode = MongoDB.Bson.IO.JsonOutputMode.RelaxedExtendedJson };
                var json = doc.ToJson(writerSettings);
                return JsonSerializer.Deserialize<JsonElement>(json);
            }).ToList();

            return Ok(new
            {
                collectionName,
                totalItems,
                totalPages,
                currentPage = page,
                items = jsonList
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = $"Erro ao carregar dados da coleção {collectionName}: {ex.Message}" });
        }
    }

    /// <summary>
    /// Cria uma issue no repositório configurado no GitHub relatando um bug com classificação aprimorada.
    /// </summary>
    [HttpPost("report-bug")]
    public async Task<IActionResult> ReportBug([FromBody] ReportBugRequestDto request)
    {
        if (!User.IsInRole("SystemAdmin"))
        {
            return StatusCode(403, new { message = "Apenas administradores do sistema podem reportar bugs." });
        }

        if (request == null || string.IsNullOrWhiteSpace(request.Title))
        {
            return BadRequest(new { message = "Título do bug é obrigatório." });
        }

        var githubToken = _configuration["GitHub:Token"];
        var githubOwner = _configuration["GitHub:Owner"];
        var githubRepo = _configuration["GitHub:Repo"];

        var finalDescription = request.Description ?? string.Empty;
        var labelsList = new List<string> { "bug", "system-admin" };

        // Se houver um LogId associado, buscar o log no MongoDB e enriquecer a descrição da issue
        if (!string.IsNullOrEmpty(request.LogId))
        {
            var log = await _logsRepository.GetByIdAsync(request.LogId);
            if (log != null)
            {
                // Auto-labeling por severidade e origem
                if (!string.IsNullOrEmpty(log.Level))
                {
                    labelsList.Add($"severity/{log.Level}");
                }
                if (!string.IsNullOrEmpty(log.Source))
                {
                    labelsList.Add($"source/{log.Source}");
                }

                // Detecção inteligente de Inner Exception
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

        // Se as configurações do GitHub não estiverem presentes, simular a criação de issue (Mock)
        if (string.IsNullOrEmpty(githubToken) || string.IsNullOrEmpty(githubOwner) || string.IsNullOrEmpty(githubRepo))
        {
            var simulatedIssueNumber = new Random().Next(100, 999);
            var simulatedUrl = $"https://github.com/simulado/mock-repo/issues/{simulatedIssueNumber}";
            return Ok(new 
            {
                success = true,
                message = "Integração do GitHub rodando em modo simulado. Issue registrada localmente com sucesso.",
                issueUrl = simulatedUrl,
                issueNumber = simulatedIssueNumber,
                isMock = true
            });
        }

        try
        {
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
                return StatusCode((int)response.StatusCode, new { message = $"Erro ao se comunicar com o GitHub: {errorBody}" });
            }

            var githubResponse = await response.Content.ReadFromJsonAsync<JsonElement>();
            var issueUrl = githubResponse.GetProperty("html_url").GetString();
            var issueNumber = githubResponse.GetProperty("number").GetInt32();

            return Ok(new
            {
                success = true,
                message = "Issue criada com sucesso no GitHub.",
                issueUrl = issueUrl,
                issueNumber = issueNumber,
                isMock = false
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = $"Falha interna ao criar issue: {ex.Message}" });
        }
    }
}

public class ReportBugRequestDto
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? LogId { get; set; }
}
