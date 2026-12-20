using System.Net;
using System.Text.Json;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using HomeSync.Api.Services;

namespace HomeSync.Api.Middleware;

/// <summary>
/// Middleware global que captura exceções não tratadas, registra no banco de dados e retorna uma resposta JSON amigável.
/// </summary>
public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IWebHostEnvironment _env;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger, IWebHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context, HomeSync.Api.Architecture.CQRS.IMediatorBus mediator)
    {
        try
        {
            await _next(context);

            if (!context.Response.HasStarted &&
                context.Response.StatusCode >= 400 &&
                context.Response.StatusCode < 600 &&
                string.IsNullOrEmpty(context.Response.ContentType))
            {
                await HandleEmptyErrorResponseAsync(context);
            }
        }
        catch (HomeSync.Api.Exceptions.HttpResponseException ex)
        {
            _logger.LogWarning("Falha de Negócio ({Status}): {Message}", ex.StatusCode, ex.Message);
            await HandleHttpResponseExceptionAsync(context, ex);
        }
        catch (Exception ex) when (HomeSync.Api.Architecture.CQRS.UniqueViolation.Matches(ex))
        {
            // Colisão em índice único que sobreviveu à repetição do MediatorBus: é conflito de
            // verdade (dois nomes iguais), não falha do servidor. 409 em vez de 500.
            _logger.LogWarning(ex, "Conflito de unicidade não resolvido: {Message}", ex.Message);
            await HandleHttpResponseExceptionAsync(context, new HomeSync.Api.Exceptions.ConflictException("error.concurrencyConflict"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro não tratado: {Message}", ex.Message);
            try
            {
                var request = context.Request;
                var userId = context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId) && _env.IsDevelopment())
                {
                    userId = request.Headers["X-User-Id"].ToString();
                    if (string.IsNullOrEmpty(userId)) userId = request.Query["requestingUserId"].ToString();
                }
                
                await mediator.SendAsync(new HomeSync.Api.Features.SystemLogs.LogExceptionCommand(
                    ex, 
                    request.Path, 
                    request.Method, 
                    request.Headers["User-Agent"].ToString(), 
                    userId
                ));
            }
            catch (Exception logEx)
            {
                _logger.LogWarning(logEx, "Falha ao gravar log no banco. A exceção original prosseguirá.");
            }
            await HandleExceptionAsync(context, ex);
        }
    }

    private static async Task HandleHttpResponseExceptionAsync(HttpContext context, HomeSync.Api.Exceptions.HttpResponseException exception)
    {
        // Se a resposta já começou a ser enviada (streaming/escrita parcial), mexer no StatusCode
        // lança InvalidOperationException e mascara a exceção original. Já foi logada no catch.
        if (context.Response.HasStarted) return;

        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = exception.StatusCode;

        var response = new
        {
            type = $"https://tools.ietf.org/html/rfc7231#section-6.5",
            title = exception.Title,
            status = exception.StatusCode,
            detail = exception.Message,
            instance = context.Request.Path.Value
        };

        var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }

    private static async Task HandleEmptyErrorResponseAsync(HttpContext context)
    {
        context.Response.ContentType = "application/problem+json";
        string friendlyMessage = context.Response.StatusCode switch
        {
            400 => "error.badRequest",
            401 => "error.unauthorized",
            403 => "error.forbidden",
            404 => "error.notFound",
            405 => "error.methodNotAllowed",
            _ => "error.internalServerError"
        };

        string title = context.Response.StatusCode switch
        {
            400 => "Bad Request",
            401 => "Unauthorized",
            403 => "Forbidden",
            404 => "Not Found",
            405 => "Method Not Allowed",
            _ => "Error"
        };

        var response = new
        {
            type = $"https://tools.ietf.org/html/rfc7231#section-6.5",
            title = title,
            status = context.Response.StatusCode,
            detail = friendlyMessage,
            instance = context.Request.Path.Value
        };

        var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        // Resposta já iniciada: não dá para trocar o StatusCode sem lançar e mascarar a original
        // (já logada no catch acima).
        if (context.Response.HasStarted) return;

        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;

        string detailMessage = _env.IsDevelopment()
            ? exception.Message
            : "Ocorreu um erro interno ao processar a requisição no servidor. Os detalhes foram registrados para o administrador.";

        var response = new
        {
            type = "https://tools.ietf.org/html/rfc7231#section-6.6.1",
            title = "Internal Server Error",
            status = (int)HttpStatusCode.InternalServerError,
            detail = detailMessage,
            instance = context.Request.Path.Value
        };

        var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }
}
