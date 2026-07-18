using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using Microsoft.Extensions.Configuration;

namespace HomeSync.Api.Features.SystemLogs;

public record CloseGitHubIssueCommand(int IssueNumber, string? StateReason = "completed") : ICommand<object>;

public class CloseGitHubIssueCommandHandler : ICommandHandler<CloseGitHubIssueCommand, object>
{
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;

    public CloseGitHubIssueCommandHandler(IConfiguration configuration, IHttpClientFactory httpClientFactory)
    {
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<object> HandleAsync(CloseGitHubIssueCommand command, CancellationToken cancellationToken = default)
    {
        var githubToken = _configuration["GitHub:Token"];
        var githubOwner = _configuration["GitHub:Owner"];
        var githubRepo = _configuration["GitHub:Repo"];

        if (string.IsNullOrEmpty(githubToken) || string.IsNullOrEmpty(githubOwner) || string.IsNullOrEmpty(githubRepo))
        {
            // Simulação local
            return new
            {
                success = true,
                message = $"Issue #{command.IssueNumber} fechada com sucesso no repositório simulado.",
                state = "closed",
                state_reason = command.StateReason
            };
        }

        var httpClient = _httpClientFactory.CreateClient("GitHub");
        httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", githubToken);
        httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        httpClient.DefaultRequestHeaders.Add("User-Agent", "HomeSync-Api");
        httpClient.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");

        var payload = new
        {
            state = "closed",
            state_reason = command.StateReason ?? "completed"
        };

        var requestUrl = $"https://api.github.com/repos/{githubOwner}/{githubRepo}/issues/{command.IssueNumber}";
        
        // PATCH request is performed via SendAsync
        var request = new HttpRequestMessage(new HttpMethod("PATCH"), requestUrl)
        {
            Content = JsonContent.Create(payload)
        };

        var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new Exception($"Erro ao fechar issue no GitHub: {err}");
        }

        return new
        {
            success = true,
            message = $"Issue #{command.IssueNumber} fechada com sucesso no GitHub.",
            state = "closed",
            state_reason = command.StateReason
        };
    }
}
