using AutoMapper;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Hubs;
using HomeSync.Api.Mappings;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace HomeSync.Api.Tests.Controllers;

public abstract class ControllerTestBase
{
    protected readonly Mock<IMediatorBus> MediatorMock = new();
    protected readonly IMapper Mapper;
    protected readonly Mock<IHubContext<SyncHub>> HubContextMock = new();
    private readonly Mock<IHubClients> _clientsMock = new();
    private readonly Mock<IClientProxy> _groupMock = new();

    protected ControllerTestBase()
    {
        // AutoMapper 16+ requer ILoggerFactory no container
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAutoMapper(cfg => cfg.AddProfile<MappingProfile>());
        var sp = services.BuildServiceProvider();
        Mapper = sp.GetRequiredService<IMapper>();

        HubContextMock.Setup(h => h.Clients).Returns(_clientsMock.Object);
        _clientsMock.Setup(c => c.Group(It.IsAny<string>())).Returns(_groupMock.Object);
        _groupMock
            .Setup(g => g.SendCoreAsync(
                It.IsAny<string>(), It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    protected void SetupControllerContext(ControllerBase controller, System.Security.Claims.ClaimsPrincipal? user = null)
    {
        var services = new ServiceCollection()
            .AddSingleton(Mapper)
            .AddSingleton(MediatorMock.Object)
            .BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = services };
        if (user != null)
            httpContext.User = user;

        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
    }
}
