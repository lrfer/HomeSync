using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using Microsoft.Extensions.Configuration;

namespace HomeSync.Api.Features.SystemLogs;

public record ReopenGitHubIssueCommand(int IssueNumber) : ICommand<object>;

public class ReopenGitHubIssueCommandHandler : ICommandHandler<ReopenGitHubIssueCommand, object>
{
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;

    public ReopenGitHubIssueCommandHandler(IConfiguration configuration, IHttpClientFactory httpClientFactory)
    {
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<object> HandleAsync(ReopenGitHubIssueCommand command, CancellationToken cancellationToken = default)
    {
        var githubToken = _configuration["GitHub:Token"];
        var githubOwner = _configuration["GitHub:Owner"];
        var githubRepo = _configuration["GitHub:Repo"];

        if (string.IsNullOrEmpty(githubToken) || string.IsNullOrEmpty(githubOwner) || string.IsNullOrEmpty(githubRepo))
        {
            return new
            {
                success = true,
                message = $"Issue #{command.IssueNumber} reaberta com sucesso no repositório simulado.",
                state = "open",
                state_reason = (string?)null
            };
        }

        var httpClient = _httpClientFactory.CreateClient("GitHub");
        httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", githubToken);
        httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        httpClient.DefaultRequestHeaders.Add("User-Agent", "HomeSync-Api");
        httpClient.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");

        var payload = new
        {
            state = "open",
            state_reason = (string?)null
        };

        var requestUrl = $"https://api.github.com/repos/{githubOwner}/{githubRepo}/issues/{command.IssueNumber}";
        
        var request = new HttpRequestMessage(new HttpMethod("PATCH"), requestUrl)
        {
            Content = JsonContent.Create(payload)
        };

        var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new Exception($"Erro ao reabrir issue no GitHub: {err}");
        }

        return new
        {
            success = true,
            message = $"Issue #{command.IssueNumber} reaberta com sucesso no GitHub.",
            state = "open",
            state_reason = (string?)null
        };
    }
}
