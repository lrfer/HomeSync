using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using AutoMapper;
using Microsoft.Extensions.DependencyInjection;

namespace HomeSync.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize]
public abstract class BaseApiController : ControllerBase
{
    private IMapper? _mapper;
    protected IMapper Mapper => _mapper ??= HttpContext.RequestServices.GetRequiredService<IMapper>();

    private HomeSync.Api.Architecture.CQRS.IMediatorBus? _mediator;
    protected HomeSync.Api.Architecture.CQRS.IMediatorBus Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<HomeSync.Api.Architecture.CQRS.IMediatorBus>();

    /// <summary>
    /// Mapeia o objeto de origem para o tipo de destino e retorna um status 200 OK.
    /// </summary>
    protected ActionResult<TDestination> OkMap<TDestination>(object source)
    {
        return Ok(Mapper.Map<TDestination>(source));
    }

    /// <summary>
    /// Mapeia o objeto de origem para o tipo de destino e retorna um status 200 OK.
    /// Caso o objeto seja nulo, lança uma NotFoundException.
    /// </summary>
    protected ActionResult<TDestination> OkMapOrNotFound<TDestination>(object? source, string? errorMessage = null)
    {
        if (source is null)
        {
            throw new Exceptions.NotFoundException(errorMessage ?? "O recurso solicitado não foi encontrado.");
        }
        return Ok(Mapper.Map<TDestination>(source));
    }
}
