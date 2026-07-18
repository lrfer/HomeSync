using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using Microsoft.Extensions.Configuration;

namespace HomeSync.Api.Features.SystemLogs;

public record CreateGitHubIssueCommentCommand(int IssueNumber, string Body) : ICommand<object>;

public class CreateGitHubIssueCommentCommandHandler : ICommandHandler<CreateGitHubIssueCommentCommand, object>
{
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;

    public CreateGitHubIssueCommentCommandHandler(IConfiguration configuration, IHttpClientFactory httpClientFactory)
    {
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<object> HandleAsync(CreateGitHubIssueCommentCommand command, CancellationToken cancellationToken = default)
    {
        var githubToken = _configuration["GitHub:Token"];
        var githubOwner = _configuration["GitHub:Owner"];
        var githubRepo = _configuration["GitHub:Repo"];

        if (string.IsNullOrEmpty(githubToken) || string.IsNullOrEmpty(githubOwner) || string.IsNullOrEmpty(githubRepo))
        {
            // Simulação local
            return new
            {
                id = new Random().Next(100, 999),
                body = command.Body,
                user = new { login = "luiz_dev", avatar_url = "https://github.com/identicons/luiz.png" },
                created_at = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                simulated = true
            };
        }

        var httpClient = _httpClientFactory.CreateClient("GitHub");
        httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", githubToken);
        httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        httpClient.DefaultRequestHeaders.Add("User-Agent", "HomeSync-Api");
        httpClient.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");

        var payload = new
        {
            body = command.Body
        };

        var response = await httpClient.PostAsJsonAsync($"https://api.github.com/repos/{githubOwner}/{githubRepo}/issues/{command.IssueNumber}/comments", payload, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new Exception($"Erro ao criar comentário no GitHub: {err}");
        }

        return await response.Content.ReadFromJsonAsync<object>(cancellationToken: cancellationToken) ?? new { };
    }
}
