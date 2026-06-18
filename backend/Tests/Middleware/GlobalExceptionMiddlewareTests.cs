using System.IO;
using System.Text.Json;
using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.SystemLogs;
using HomeSync.Api.Middleware;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;

namespace HomeSync.Api.Tests.Middleware;

public class GlobalExceptionMiddlewareTests
{
    private readonly Mock<IMediatorBus> _mediatorMock = new();
    private readonly Mock<ILogger<GlobalExceptionMiddleware>> _loggerMock = new();
    private readonly Mock<IWebHostEnvironment> _envMock = new();

    public GlobalExceptionMiddlewareTests()
    {
        _envMock.Setup(e => e.EnvironmentName).Returns(Environments.Production);
    }

    private GlobalExceptionMiddleware CriarMiddleware(RequestDelegate? next = null)
    {
        next ??= _ => Task.CompletedTask;
        return new GlobalExceptionMiddleware(next, _loggerMock.Object, _envMock.Object);
    }

    private static DefaultHttpContext CriarContexto()
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        return ctx;
    }

    private static async Task<string> LerBodyAsync(HttpContext ctx)
    {
        ctx.Response.Body.Position = 0;
        return await new StreamReader(ctx.Response.Body).ReadToEndAsync();
    }

    // ──── Caminho feliz ────

    [Fact]
    public async Task InvokeAsync_SemExcecao_ChamaNextEMantemStatus200()
    {
        var nextCalled = false;
        var sut = CriarMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var ctx = CriarContexto();

        await sut.InvokeAsync(ctx, _mediatorMock.Object);

        nextCalled.Should().BeTrue();
        ctx.Response.StatusCode.Should().Be(200);
    }

    // ──── HttpResponseException ────

    [Fact]
    public async Task InvokeAsync_NotFoundException_Retorna404()
    {
        var sut = CriarMiddleware(_ => throw new NotFoundException("item não encontrado"));
        var ctx = CriarContexto();

        await sut.InvokeAsync(ctx, _mediatorMock.Object);

        ctx.Response.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task InvokeAsync_BadRequestException_Retorna400()
    {
        var sut = CriarMiddleware(_ => throw new BadRequestException("dados inválidos"));
        var ctx = CriarContexto();

        await sut.InvokeAsync(ctx, _mediatorMock.Object);

        ctx.Response.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task InvokeAsync_HttpResponseException_ContentTypeProblemJson()
    {
        var sut = CriarMiddleware(_ => throw new ForbiddenException("sem permissão"));
        var ctx = CriarContexto();

        await sut.InvokeAsync(ctx, _mediatorMock.Object);

        ctx.Response.ContentType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task InvokeAsync_HttpResponseException_BodyContemDetalhe()
    {
        var sut = CriarMiddleware(_ => throw new NotFoundException("receita não encontrada"));
        var ctx = CriarContexto();

        await sut.InvokeAsync(ctx, _mediatorMock.Object);

        var body = await LerBodyAsync(ctx);
        var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("detail").GetString().Should().Be("receita não encontrada");
    }

    [Fact]
    public async Task InvokeAsync_HttpResponseException_NaoDisparaLogExceptionCommand()
    {
        var sut = CriarMiddleware(_ => throw new NotFoundException("não encontrado"));
        var ctx = CriarContexto();

        await sut.InvokeAsync(ctx, _mediatorMock.Object);

        _mediatorMock.Verify(
            m => m.SendAsync(It.IsAny<LogExceptionCommand>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ──── Exception genérica ────

    [Fact]
    public async Task InvokeAsync_ExcecaoGenerica_Retorna500()
    {
        var sut = CriarMiddleware(_ => throw new InvalidOperationException("falha interna"));
        var ctx = CriarContexto();
        _mediatorMock
            .Setup(m => m.SendAsync(It.IsAny<LogExceptionCommand>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await sut.InvokeAsync(ctx, _mediatorMock.Object);

        ctx.Response.StatusCode.Should().Be(500);
    }

    [Fact]
    public async Task InvokeAsync_ExcecaoGenerica_DisparaLogExceptionCommand()
    {
        var sut = CriarMiddleware(_ => throw new Exception("erro inesperado"));
        var ctx = CriarContexto();
        _mediatorMock
            .Setup(m => m.SendAsync(It.IsAny<LogExceptionCommand>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await sut.InvokeAsync(ctx, _mediatorMock.Object);

        _mediatorMock.Verify(
            m => m.SendAsync(It.IsAny<LogExceptionCommand>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_ExcecaoGenerica_ContentTypeProblemJson()
    {
        var sut = CriarMiddleware(_ => throw new Exception("falha"));
        var ctx = CriarContexto();
        _mediatorMock
            .Setup(m => m.SendAsync(It.IsAny<LogExceptionCommand>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await sut.InvokeAsync(ctx, _mediatorMock.Object);

        ctx.Response.ContentType.Should().Be("application/problem+json");
    }

    // ──── Resposta 4xx vazia (sem body) ────

    [Fact]
    public async Task InvokeAsync_Resposta4xxSemBody_AdicionaProblemJson()
    {
        var sut = CriarMiddleware(ctx =>
        {
            ctx.Response.StatusCode = 404;
            return Task.CompletedTask;
        });
        var ctx = CriarContexto();

        await sut.InvokeAsync(ctx, _mediatorMock.Object);

        ctx.Response.ContentType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task InvokeAsync_Resposta4xxComContentType_NaoSubstitui()
    {
        // Se a resposta já tem ContentType, o middleware não deve sobrescrever
        var sut = CriarMiddleware(ctx =>
        {
            ctx.Response.StatusCode = 400;
            ctx.Response.ContentType = "application/json";
            return Task.CompletedTask;
        });
        var ctx = CriarContexto();

        await sut.InvokeAsync(ctx, _mediatorMock.Object);

        ctx.Response.ContentType.Should().Be("application/json");
    }
}
