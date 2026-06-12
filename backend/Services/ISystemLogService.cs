using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace HomeSync.Api.Services;

public interface ISystemLogService
{
    Task LogExceptionAsync(Exception exception, HttpContext context);
}
