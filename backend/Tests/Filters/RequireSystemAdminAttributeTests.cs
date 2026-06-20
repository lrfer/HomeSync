using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Filters;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace HomeSync.Api.Tests.Filters;

public class RequireSystemAdminAttributeTests
{
    private readonly Mock<IMediatorBus> _mediatorMock = new();
    private readonly Mock<IUserContext> _userContextMock = new();

    private ActionExecutingContext CreateContext(CachedUserPermissions? cachedPerms, User? fallbackRequester)
    {
        var services = new ServiceCollection();
        services.AddSingleton(_mediatorMock.Object);
        services.AddSingleton(_userContextMock.Object);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider()
        };

        if (cachedPerms != null)
        {
            httpContext.Items["UserPermissions"] = cachedPerms;
        }

        var routeData = new RouteData();
        var actionContext = new ActionContext(httpContext, routeData, new ActionDescriptor());
        var context = new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), new Dictionary<string, object?>(), controller: new object());

        if (fallbackRequester != null)
        {
            _mediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
                         .ReturnsAsync(fallbackRequester);
        }

        return context;
    }

    [Fact]
    public async Task OnActionExecutionAsync_CachedPerms_SystemAdmin_Sucesso()
    {
        var filter = new RequireSystemAdminAttribute();
        var context = CreateContext(new CachedUserPermissions(Roles.SystemAdmin, new List<string>(), null), null);
        var nextMock = new Mock<ActionExecutionDelegate>();

        await filter.OnActionExecutionAsync(context, nextMock.Object);

        nextMock.Verify(n => n(), Times.Once);
    }

    [Fact]
    public async Task OnActionExecutionAsync_CachedPerms_NotAdmin_LancaForbidden()
    {
        var filter = new RequireSystemAdminAttribute();
        var context = CreateContext(new CachedUserPermissions(Roles.FamilyAdmin, new List<string>(), "fam1"), null);
        var nextMock = new Mock<ActionExecutionDelegate>();

        var act = async () => await filter.OnActionExecutionAsync(context, nextMock.Object);

        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("error.systemAdminGlobalAccessOnly");
    }

    [Fact]
    public async Task OnActionExecutionAsync_Fallback_SystemAdmin_Sucesso()
    {
        var filter = new RequireSystemAdminAttribute();
        _userContextMock.Setup(u => u.UserId).Returns("u1");
        
        var user = new User { Id = "u1", Role = Roles.SystemAdmin, AllowedTabs = [] };
        var context = CreateContext(null, user);
        var nextMock = new Mock<ActionExecutionDelegate>();

        await filter.OnActionExecutionAsync(context, nextMock.Object);

        nextMock.Verify(n => n(), Times.Once);
    }
    [Fact]
    public async Task OnActionExecutionAsync_Fallback_NotAdmin_LancaForbidden()
    {
        var filter = new RequireSystemAdminAttribute();
        _userContextMock.Setup(u => u.UserId).Returns("u1");
        
        var user = new User { Id = "u1", Role = Roles.Member, AllowedTabs = [] };
        var context = CreateContext(null, user);
        var nextMock = new Mock<ActionExecutionDelegate>();

        var act = async () => await filter.OnActionExecutionAsync(context, nextMock.Object);

        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("error.systemAdminGlobalAccessOnly");
    }

    [Fact]
    public async Task OnActionExecutionAsync_Fallback_NullRequester_LancaForbidden()
    {
        var filter = new RequireSystemAdminAttribute();
        _userContextMock.Setup(u => u.UserId).Returns("u1");
        
        var context = CreateContext(null, null);
        var nextMock = new Mock<ActionExecutionDelegate>();

        var act = async () => await filter.OnActionExecutionAsync(context, nextMock.Object);

        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("error.systemAdminGlobalAccessOnly");
    }
}
