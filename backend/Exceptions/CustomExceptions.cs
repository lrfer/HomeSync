using System;

namespace HomeSync.Api.Exceptions;

/// <summary>
/// Exceção base para erros de negócio e respostas HTTP tratadas pelo middleware.
/// </summary>
public abstract class HttpResponseException : Exception
{
    public int StatusCode { get; }
    public string Title { get; }

    protected HttpResponseException(int statusCode, string title, string message) : base(message)
    {
        StatusCode = statusCode;
        Title = title;
    }
}

/// <summary>
/// Exceção que resulta em um erro HTTP 404 (Not Found).
/// </summary>
public class NotFoundException : HttpResponseException
{
    public NotFoundException(string message) : base(404, "Not Found", message)
    {
    }
}

/// <summary>
/// Exceção que resulta em um erro HTTP 403 (Forbidden).
/// </summary>
public class ForbiddenException : HttpResponseException
{
    public ForbiddenException(string message) : base(403, "Forbidden", message)
    {
    }
}

/// <summary>
/// Exceção que resulta em um erro HTTP 400 (Bad Request).
/// </summary>
public class BadRequestException : HttpResponseException
{
    public BadRequestException(string message) : base(400, "Bad Request", message)
    {
    }
}

/// <summary>
/// Exceção que resulta em um erro HTTP 409 (Conflict).
/// </summary>
public class ConflictException : HttpResponseException
{
    public ConflictException(string message) : base(409, "Conflict", message)
    {
    }
}

/// <summary>
/// Exceção que resulta em um erro HTTP 401 (Unauthorized).
/// </summary>
public class UnauthorizedException : HttpResponseException
{
    public UnauthorizedException(string message) : base(401, "Unauthorized", message)
    {
    }
}

/// <summary>
/// Exceção que resulta em um erro HTTP 503 (Service Unavailable) — dependência externa
/// (ex.: IA/Gemini) indisponível. Em produção é preferível falhar explicitamente a
/// devolver dados fabricados (R19-A3).
/// </summary>
public class ServiceUnavailableException : HttpResponseException
{
    public ServiceUnavailableException(string message) : base(503, "Service Unavailable", message)
    {
    }
}

/// <summary>
/// 429 de domínio. O rate limiter do ASP.NET cuida do limite por IP/endpoint; esta exceção é
/// para quando a regra de negócio decide travar (ex.: conta bloqueada por tentativas erradas).
/// </summary>
public class TooManyRequestsException : HttpResponseException
{
    public TooManyRequestsException(string message) : base(429, "Too Many Requests", message)
    {
    }
}
