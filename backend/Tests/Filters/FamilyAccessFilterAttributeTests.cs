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

public class FamilyAccessFilterAttributeTests
{
    private readonly Mock<IMediatorBus> _mediatorMock = new();
    private readonly Mock<IUserContext> _userContextMock = new();

    private ActionExecutingContext CreateContext(string? familyIdArg, CachedUserPermissions? cachedPerms, User? fallbackRequester)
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

        if (familyIdArg != null)
        {
            context.ActionArguments["familyId"] = familyIdArg;
        }

        if (fallbackRequester != null)
        {
            _mediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
                         .ReturnsAsync(fallbackRequester);
        }

        return context;
    }

    [Fact]
    public async Task OnActionExecutionAsync_CachedPerms_OwnFamily_Sucesso()
    {
        var filter = new FamilyAccessFilterAttribute("error");
        var context = CreateContext("fam1", new CachedUserPermissions(Roles.Member, new List<string>(), "fam1"), null);
        var nextMock = new Mock<ActionExecutionDelegate>();

        await filter.OnActionExecutionAsync(context, nextMock.Object);

        nextMock.Verify(n => n(), Times.Once);
    }

    [Fact]
    public async Task OnActionExecutionAsync_CachedPerms_SystemAdmin_Sucesso()
    {
        var filter = new FamilyAccessFilterAttribute("error");
        var context = CreateContext("fam1", new CachedUserPermissions(Roles.SystemAdmin, new List<string>(), "outra"), null);
        var nextMock = new Mock<ActionExecutionDelegate>();

        await filter.OnActionExecutionAsync(context, nextMock.Object);

        nextMock.Verify(n => n(), Times.Once);
    }

    [Fact]
    public async Task OnActionExecutionAsync_CachedPerms_WrongFamily_LancaForbidden()
    {
        var filter = new FamilyAccessFilterAttribute("error.onlyQueryOwnFamily");
        var context = CreateContext("fam1", new CachedUserPermissions(Roles.Member, new List<string>(), "fam2"), null);
        var nextMock = new Mock<ActionExecutionDelegate>();

        var act = async () => await filter.OnActionExecutionAsync(context, nextMock.Object);

        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("error.onlyQueryOwnFamily");
    }

    [Fact]
    public async Task OnActionExecutionAsync_Fallback_OwnFamily_Sucesso()
    {
        var filter = new FamilyAccessFilterAttribute("error");
        _userContextMock.Setup(u => u.UserId).Returns("u1");
        _userContextMock.Setup(u => u.FamilyId).Returns("fam1");
        
        var user = new User { Id = "u1", Role = Roles.Member, FamilyId = "fam1", AllowedTabs = [] };
        var context = CreateContext("fam1", null, user);
        var nextMock = new Mock<ActionExecutionDelegate>();

        await filter.OnActionExecutionAsync(context, nextMock.Object);

        nextMock.Verify(n => n(), Times.Once);
    }
    [Fact]
    public async Task OnActionExecutionAsync_Fallback_WrongFamily_LancaForbidden()
    {
        var filter = new FamilyAccessFilterAttribute("error");
        _userContextMock.Setup(u => u.UserId).Returns("u1");
        _userContextMock.Setup(u => u.FamilyId).Returns("fam1");
        
        var user = new User { Id = "u1", Role = Roles.Member, FamilyId = "fam1", AllowedTabs = [] };
        var context = CreateContext("fam2", null, user);
        var nextMock = new Mock<ActionExecutionDelegate>();

        var act = async () => await filter.OnActionExecutionAsync(context, nextMock.Object);

        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("error");
    }

    [Fact]
    public async Task OnActionExecutionAsync_NoFamilyIdArg_Sucesso()
    {
        var filter = new FamilyAccessFilterAttribute("error");
        var context = CreateContext(null, new CachedUserPermissions(Roles.Member, new List<string>(), "fam1"), null);
        var nextMock = new Mock<ActionExecutionDelegate>();

        await filter.OnActionExecutionAsync(context, nextMock.Object);

        nextMock.Verify(n => n(), Times.Once);
    }
}
