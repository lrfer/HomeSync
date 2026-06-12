using System;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Microsoft.AspNetCore.Http;

namespace HomeSync.Api.Services;

public class SystemLogService : ISystemLogService
{
    private readonly IRepository<SystemLog> _logsRepository;

    public SystemLogService(IRepository<SystemLog> logsRepository)
    {
        _logsRepository = logsRepository;
    }

    public async Task LogExceptionAsync(Exception exception, HttpContext context)
    {
        try
        {
            var request = context.Request;
            var log = new SystemLog
            {
                Level = "Error",
                Source = "Backend",
                Message = exception.Message,
                StackTrace = exception.StackTrace,
                RequestPath = request.Path,
                RequestMethod = request.Method,
                UserAgent = request.Headers["User-Agent"].ToString(),
                UserId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value 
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
