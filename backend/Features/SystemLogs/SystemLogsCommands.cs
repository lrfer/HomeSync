using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace HomeSync.Api.Features.SystemLogs;

// --- Commands ---

public record LogExceptionCommand(Exception Exception, HttpContext HttpContext) : ICommand;

public record LogClientErrorCommand(CreateClientLogDto Request, string? UserAgent, string? RequestingUserId) : ICommand;

public record ClearSystemLogsCommand : ICommand;

public record ReportBugCommand(ReportBugRequestDto Request) : ICommand<object>;

// --- Handlers ---

public class LogExceptionCommandHandler : ICommandHandler<LogExceptionCommand>
{
    private readonly IRepository<SystemLog> _logsRepository;

    public LogExceptionCommandHandler(IRepository<SystemLog> logsRepository)
    {
        _logsRepository = logsRepository;
    }

    public async Task HandleAsync(LogExceptionCommand command, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = command.HttpContext.Request;
            var log = new SystemLog
            {
                Level = "Error",
                Source = "Backend",
                Message = command.Exception.Message,
                StackTrace = command.Exception.StackTrace,
                RequestPath = request.Path,
                RequestMethod = request.Method,
                UserAgent = request.Headers["User-Agent"].ToString(),
                UserId = command.HttpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value 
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
}

public class LogClientErrorCommandHandler : ICommandHandler<LogClientErrorCommand>
{
    private readonly IRepository<SystemLog> _logsRepository;

    public LogClientErrorCommandHandler(IRepository<SystemLog> logsRepository)
    {
        _logsRepository = logsRepository;
    }

    public async Task HandleAsync(LogClientErrorCommand command, CancellationToken cancellationToken = default)
    {
        var clientLog = new SystemLog
        {
            Level = command.Request.Level,
            Source = string.IsNullOrEmpty(command.Request.Source) || command.Request.Source == "Backend" ? "Frontend-Web" : command.Request.Source,
            Message = command.Request.Message,
            StackTrace = command.Request.StackTrace,
            RequestPath = command.Request.RequestPath,
            RequestMethod = command.Request.RequestMethod,
            UserEmail = command.Request.UserEmail,
            DeviceDetails = command.Request.DeviceDetails,
            UserAgent = command.UserAgent,
            UserId = command.RequestingUserId,
            CreatedAt = DateTime.UtcNow
        };

        await _logsRepository.CreateAsync(clientLog);
    }
}

public class ClearSystemLogsCommandHandler : ICommandHandler<ClearSystemLogsCommand>
{
    private readonly IRepository<SystemLog> _logsRepository;

    public ClearSystemLogsCommandHandler(IRepository<SystemLog> logsRepository)
    {
        _logsRepository = logsRepository;
    }

    public async Task HandleAsync(ClearSystemLogsCommand command, CancellationToken cancellationToken = default)
    {
        await _logsRepository.DeleteManyAsync(log => true);
    }
}

public class ReportBugCommandHandler : ICommandHandler<ReportBugCommand, object>
{
    private static string RedactEmail(string? email)
    {
        if (string.IsNullOrEmpty(email)) return "[sem e-mail]";
        var atIndex = email.IndexOf('@');
        if (atIndex <= 1) return "***@[redacted]";
        return email[0] + new string('*', Math.Min(atIndex - 1, 4)) + email[atIndex..];
    }

    private static string TruncateId(string? id) =>
        string.IsNullOrEmpty(id) ? "[sem id]" : (id.Length > 8 ? id[..8] + "…" : id);

    private readonly IRepository<SystemLog> _logsRepository;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;

    public ReportBugCommandHandler(
        IRepository<SystemLog> logsRepository,
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory)
    {
        _logsRepository = logsRepository;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<object> HandleAsync(ReportBugCommand command, CancellationToken cancellationToken = default)
    {
        var request = command.Request;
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
                                   $"* **Dispositivo:** `[redacted]`\n" +
                                   $"* **Usuário:** {RedactEmail(log.UserEmail)} (`{TruncateId(log.UserId)}`)\n" +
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

        var response = await httpClient.PostAsJsonAsync($"https://api.github.com/repos/{githubOwner}/{githubRepo}/issues", payload, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new Exception($"Erro ao se comunicar com o GitHub: {errorBody}");
        }

        var githubResponse = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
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
