using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.SystemLogs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HomeSync.Api.Controllers;

public class LogsController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly IUserContext _userContext;

    public LogsController(IMediatorBus mediator, IUserContext userContext)
    {
        _mediator = mediator;
        _userContext = userContext;
    }

    /// <summary>
    /// Grava logs enviados do frontend web ou mobile (crash reports).
    /// </summary>
    [HttpPost("client")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> LogClientError([FromBody] CreateClientLogDto request)
    {
        var userAgent = Request.Headers["User-Agent"].ToString();
        var requestingUserId = _userContext.UserId;

        await _mediator.SendAsync(new LogClientErrorCommand(request, userAgent, requestingUserId));
        return Ok(new { success = true });
    }

    /// <summary>
    /// Retorna a lista paginada de logs para o administrador do sistema.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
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
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem visualizar os logs.");
        }

        var (logs, totalItems, totalPages) = await _mediator.QueryAsync(new GetSystemLogsQuery(level, source, search, from, to, page, pageSize));

        return Ok(new
        {
            logs,
            totalItems,
            totalPages,
            currentPage = page
        });
    }

    /// <summary>
    /// Limpa todos os logs do banco de dados.
    /// </summary>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ClearLogs([FromQuery] string requestingUserId)
    {
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem limpar os logs.");
        }

        await _mediator.SendAsync(new ClearSystemLogsCommand());
        return Ok(new { success = true, message = "Todos os logs foram excluídos com sucesso." });
    }

    /// <summary>
    /// Retorna o tamanho de armazenamento do banco e alertas de limite.
    /// </summary>
    [HttpGet("db-stats")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDbStats([FromQuery] string requestingUserId)
    {
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem visualizar as estatísticas.");
        }

        var stats = await _mediator.QueryAsync(new GetDbStatsQuery());
        return Ok(stats);
    }

    /// <summary>
    /// Retorna a lista de coleções no banco de dados MongoDB.
    /// </summary>
    [HttpGet("db-collections")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDbCollections([FromQuery] string requestingUserId)
    {
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem visualizar coleções do banco.");
        }

        var collections = await _mediator.QueryAsync(new GetDbCollectionsQuery());
        return Ok(collections);
    }

    /// <summary>
    /// Retorna dados brutos formatados em JSON de uma coleção MongoDB específica.
    /// </summary>
    [HttpGet("db-collections/{collectionName}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetCollectionData(
        string collectionName,
        [FromQuery] string requestingUserId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem visualizar registros do banco.");
        }

        var (items, totalItems, totalPages) = await _mediator.QueryAsync(new GetCollectionDataQuery(collectionName, page, pageSize));

        return Ok(new
        {
            collectionName,
            totalItems,
            totalPages,
            currentPage = page,
            items
        });
    }

    /// <summary>
    /// Cria uma issue no repositório configurado no GitHub relatando um bug com classificação aprimorada.
    /// </summary>
    [HttpPost("report-bug")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ReportBug([FromBody] ReportBugRequestDto request)
    {
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem reportar bugs.");
        }

        if (request == null || string.IsNullOrWhiteSpace(request.Title))
        {
            throw new Exceptions.BadRequestException("Título do bug é obrigatório.");
        }

        var result = await _mediator.SendAsync(new ReportBugCommand(request));
        return Ok(result);
    }

    /// <summary>
    /// Retorna a lista de issues do GitHub.
    /// </summary>
    [HttpGet("github-issues")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetGitHubIssues([FromQuery] string requestingUserId)
    {
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem visualizar as issues.");
        }

        var issues = await _mediator.QueryAsync(new GetGitHubIssuesQuery());
        return Ok(issues);
    }

    /// <summary>
    /// Retorna a linha do tempo (timeline) de uma issue específica do GitHub.
    /// </summary>
    [HttpGet("github-issues/{issueNumber}/timeline")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetGitHubIssueTimeline(int issueNumber, [FromQuery] string requestingUserId)
    {
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem visualizar a linha do tempo das issues.");
        }

        var timeline = await _mediator.QueryAsync(new GetGitHubIssueTimelineQuery(issueNumber));
        return Ok(timeline);
    }

    /// <summary>
    /// Fecha/finaliza uma issue específica no GitHub.
    /// </summary>
    [HttpPatch("github-issues/{issueNumber}/close")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CloseGitHubIssue(int issueNumber, [FromQuery] string? stateReason, [FromQuery] string requestingUserId)
    {
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem fechar as issues.");
        }

        var result = await _mediator.SendAsync(new CloseGitHubIssueCommand(issueNumber, stateReason));
        return Ok(result);
    }

    /// <summary>
    /// Reabre uma issue específica no GitHub.
    /// </summary>
    [HttpPatch("github-issues/{issueNumber}/reopen")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ReopenGitHubIssue(int issueNumber, [FromQuery] string requestingUserId)
    {
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem reabrir as issues.");
        }

        var result = await _mediator.SendAsync(new ReopenGitHubIssueCommand(issueNumber));
        return Ok(result);
    }

    /// <summary>
    /// Retorna os comentários de uma issue específica do GitHub.
    /// </summary>
    [HttpGet("github-issues/{issueNumber}/comments")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetGitHubIssueComments(int issueNumber, [FromQuery] string requestingUserId)
    {
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem visualizar os comentários das issues.");
        }

        var comments = await _mediator.QueryAsync(new GetGitHubIssueCommentsQuery(issueNumber));
        return Ok(comments);
    }

    /// <summary>
    /// Adiciona um novo comentário em uma issue específica do GitHub.
    /// </summary>
    [HttpPost("github-issues/{issueNumber}/comments")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateGitHubIssueComment(int issueNumber, [FromBody] CreateCommentRequestDto request, [FromQuery] string requestingUserId)
    {
        if (!User.IsInRole(Roles.SystemAdmin))
        {
            throw new Exceptions.ForbiddenException("Apenas administradores do sistema podem comentar nas issues.");
        }

        if (request == null || string.IsNullOrWhiteSpace(request.Body))
        {
            throw new Exceptions.BadRequestException("O corpo do comentário é obrigatório.");
        }

        var result = await _mediator.SendAsync(new CreateGitHubIssueCommentCommand(issueNumber, request.Body));
        return Ok(result);
    }
}
