using System.Security.Claims;
using System.Reflection;
using System.Linq;
using FluentAssertions;
using HomeSync.Api.Controllers;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Features.SystemLogs;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Moq;

namespace HomeSync.Api.Tests.Controllers;

public class LogsControllerTests : ControllerTestBase
{
    private readonly Mock<IUserContext> _userContextMock = new();
    private readonly LogsController _sut;

    public LogsControllerTests()
    {
        _sut = new LogsController(MediatorMock.Object, _userContextMock.Object);
        SetupControllerContext(_sut);
    }

    private static ClaimsPrincipal CriarAdmin() =>
        new(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.Role, Roles.SystemAdmin) }, "Bearer"));

    private static ClaimsPrincipal CriarMembro() =>
        new(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.Role, Roles.Member) }, "Bearer"));

    // ──── LogClientError ────

    [Fact]
    public async Task LogClientError_Retorna200ComSucesso()
    {
        _userContextMock.Setup(u => u.UserId).Returns("u1");
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<LogClientErrorCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);

        var result = await _sut.LogClientError(new CreateClientLogDto
        {
            Message = "Erro no front",
            Level = "Error",
            Source = "Frontend"
        });

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().NotBeNull();
    }

    // ──── GetLogs ────

    [Fact]
    public async Task GetLogs_Admin_Retorna200ComLogs()
    {
        var logs = new List<SystemLog> { new() { Id = "log-1", Message = "Erro teste" } };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetSystemLogsQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((logs, 1, 1));

        SetupControllerContext(_sut, CriarAdmin());

        var result = await _sut.GetLogs();

        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public void GetLogs_TemAtributoAuthorizeComRoleAdmin()
    {
        var method = typeof(LogsController).GetMethod(nameof(LogsController.GetLogs));
        var attribute = method?.GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .FirstOrDefault();

        attribute.Should().NotBeNull();
        attribute!.Roles.Should().Contain(Roles.SystemAdmin);
    }

    // ──── ClearLogs ────

    [Fact]
    public async Task ClearLogs_Admin_Retorna200()
    {
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<ClearSystemLogsCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);

        SetupControllerContext(_sut, CriarAdmin());

        var result = await _sut.ClearLogs();

        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public void ClearLogs_TemAtributoAuthorizeComRoleAdmin()
    {
        var method = typeof(LogsController).GetMethod(nameof(LogsController.ClearLogs));
        var attribute = method?.GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .FirstOrDefault();

        attribute.Should().NotBeNull();
        attribute!.Roles.Should().Contain(Roles.SystemAdmin);
    }
}
