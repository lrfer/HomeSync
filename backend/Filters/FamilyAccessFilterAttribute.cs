using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using System.Threading.Tasks;

namespace HomeSync.Api.Filters;

public class FamilyAccessFilterAttribute : ActionFilterAttribute
{
    private readonly string _errorMessage;

    public FamilyAccessFilterAttribute(string errorMessage = "error.onlyQueryOwnFamilyData")
    {
        _errorMessage = errorMessage;
    }

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var userContext = context.HttpContext.RequestServices.GetRequiredService<IUserContext>();
        var requestingUserId = userContext.UserId;

        // Tentar obter do HttpContext gerado pelo PermissionMiddleware
        if (context.HttpContext.Items.TryGetValue("UserPermissions", out var cachedPermsObj) && 
            cachedPermsObj is CachedUserPermissions permissions)
        {
            if (context.ActionArguments.TryGetValue("familyId", out var familyIdObj) && familyIdObj is string familyId)
            {
                bool isOwnFamily = permissions.FamilyId == familyId;
                bool isSystemAdmin = permissions.Role == Roles.SystemAdmin;

                if (!isOwnFamily && !isSystemAdmin)
                {
                    throw new Exceptions.ForbiddenException(_errorMessage);
                }
            }
        }
        else
        {
            // Fallback (não deveria acontecer se o middleware rodar antes)
            var mediator = context.HttpContext.RequestServices.GetRequiredService<IMediatorBus>();
            var requester = requestingUserId != null ? await mediator.QueryAsync(new GetUserByIdQuery(requestingUserId)) : null;

            if (context.ActionArguments.TryGetValue("familyId", out var familyIdObj) && familyIdObj is string familyId)
            {
                bool isOwnFamily = userContext.FamilyId == familyId || requester?.FamilyId == familyId;
                bool isSystemAdmin = requester?.Role == Roles.SystemAdmin;

                if (!isOwnFamily && !isSystemAdmin)
                {
                    throw new Exceptions.ForbiddenException(_errorMessage);
                }
            }
        }

        await next();
    }
}

public class RequireSystemAdminAttribute : ActionFilterAttribute
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.Items.TryGetValue("UserPermissions", out var cachedPermsObj) && 
            cachedPermsObj is CachedUserPermissions permissions)
        {
            if (permissions.Role != Roles.SystemAdmin)
            {
                throw new Exceptions.ForbiddenException("error.systemAdminGlobalAccessOnly");
            }
        }
        else
        {
            var mediator = context.HttpContext.RequestServices.GetRequiredService<IMediatorBus>();
            var userContext = context.HttpContext.RequestServices.GetRequiredService<IUserContext>();

            var requestingUserId = userContext.UserId;
            var requester = requestingUserId != null ? await mediator.QueryAsync(new GetUserByIdQuery(requestingUserId)) : null;
            if (requester == null || requester.Role != Roles.SystemAdmin)
            {
                throw new Exceptions.ForbiddenException("error.systemAdminGlobalAccessOnly");
            }
        }

        await next();
    }
}
