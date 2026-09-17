using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.SystemLogs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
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
    ///
    /// R22-F1: era o único endpoint de escrita que o cliente chamava SEM header Authorization
    /// (<c>logger.ts</c> usa <c>fetch</c> cru), mas herdava o <c>[Authorize]</c> do
    /// <see cref="BaseApiController"/> → 401 em toda chamada. Como um 401 RESOLVE o fetch em vez
    /// de lançar, o catch do cliente nunca rodava e o log era descartado em silêncio: o crash
    /// report nunca funcionou. Além disso, crash de tela de login acontece por definição sem
    /// sessão. Agora é anônimo de propósito, contido pelo rate limit por IP e pelo teto de
    /// tamanho do <c>CreateClientLogDtoValidator</c>; quando há token, o usuário é atribuído.
    /// </summary>
    [HttpPost("client")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LogsClientPolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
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
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetLogs(
        [FromQuery] string? level = null,
        [FromQuery] string? source = null,
        [FromQuery] string? search = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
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
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ClearLogs()
    {
        await _mediator.SendAsync(new ClearSystemLogsCommand());
        return Ok(new { success = true, message = "success.allLogsDeleted" });
    }

    /// <summary>
    /// Retorna o tamanho de armazenamento do banco e alertas de limite.
    /// </summary>
    [HttpGet("db-stats")]
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDbStats()
    {
        var stats = await _mediator.QueryAsync(new GetDbStatsQuery());
        return Ok(stats);
    }

    /// <summary>
    /// Retorna a lista de tabelas do banco de dados.
    /// </summary>
    [HttpGet("db-tables")]
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDbTables()
    {
        var tables = await _mediator.QueryAsync(new GetDbTablesQuery());
        return Ok(tables);
    }

    /// <summary>
    /// Retorna dados brutos formatados em JSON de uma tabela do banco de dados.
    /// </summary>
    [HttpGet("db-tables/{tableName}")]
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetTableData(
        string tableName,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        var (items, totalItems, totalPages) = await _mediator.QueryAsync(new GetTableDataQuery(tableName, page, pageSize));

        return Ok(new
        {
            tableName,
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
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ReportBug([FromBody] ReportBugRequestDto request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Title))
        {
            throw new Exceptions.BadRequestException("error.bugTitleRequired");
        }

        var result = await _mediator.SendAsync(new ReportBugCommand(request));
        return Ok(result);
    }

    /// <summary>
    /// Retorna a lista de issues do GitHub.
    /// </summary>
    [HttpGet("github-issues")]
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetGitHubIssues()
    {
        var issues = await _mediator.QueryAsync(new GetGitHubIssuesQuery());
        return Ok(issues);
    }

    /// <summary>
    /// Retorna a linha do tempo (timeline) de uma issue específica do GitHub.
    /// </summary>
    [HttpGet("github-issues/{issueNumber}/timeline")]
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetGitHubIssueTimeline(int issueNumber)
    {
        var timeline = await _mediator.QueryAsync(new GetGitHubIssueTimelineQuery(issueNumber));
        return Ok(timeline);
    }

    /// <summary>
    /// Fecha/finaliza uma issue específica no GitHub.
    /// </summary>
    [HttpPatch("github-issues/{issueNumber}/close")]
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CloseGitHubIssue(int issueNumber, [FromQuery] string? stateReason)
    {
        var result = await _mediator.SendAsync(new CloseGitHubIssueCommand(issueNumber, stateReason));
        return Ok(result);
    }

    /// <summary>
    /// Reabre uma issue específica no GitHub.
    /// </summary>
    [HttpPatch("github-issues/{issueNumber}/reopen")]
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ReopenGitHubIssue(int issueNumber)
    {
        var result = await _mediator.SendAsync(new ReopenGitHubIssueCommand(issueNumber));
        return Ok(result);
    }

    /// <summary>
    /// Retorna os comentários de uma issue específica do GitHub.
    /// </summary>
    [HttpGet("github-issues/{issueNumber}/comments")]
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetGitHubIssueComments(int issueNumber)
    {
        var comments = await _mediator.QueryAsync(new GetGitHubIssueCommentsQuery(issueNumber));
        return Ok(comments);
    }

    /// <summary>
    /// Adiciona um novo comentário em uma issue específica do GitHub.
    /// </summary>
    [HttpPost("github-issues/{issueNumber}/comments")]
    [Authorize(Roles = Roles.SystemAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateGitHubIssueComment(int issueNumber, [FromBody] CreateCommentRequestDto request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Body))
        {
            throw new Exceptions.BadRequestException("error.commentBodyRequired");
        }

        var result = await _mediator.SendAsync(new CreateGitHubIssueCommentCommand(issueNumber, request.Body));
        return Ok(result);
    }
}
