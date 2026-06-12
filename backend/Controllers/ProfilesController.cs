using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace HomeSync.Api.Controllers;

/// <summary>
/// Controlador para gerenciamento de perfis de usuário individuais na conta da família.
/// </summary>
public class ProfilesController : BaseApiController
{
    private readonly IMediatorBus _mediator;

    public ProfilesController(IMediatorBus mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Retorna todos os perfis da família do usuário logado.
    /// </summary>
    /// <response code="200">Lista de perfis retornada com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet]
    [ProducesResponseType(typeof(List<UserProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<UserProfileDto>>> GetAll()
    {
        var profiles = await _mediator.QueryAsync(new GetAllProfilesQuery());
        return OkMap<List<UserProfileDto>>(profiles);
    }

    /// <summary>
    /// Retorna os detalhes de um perfil específico pelo ID.
    /// </summary>
    /// <param name="id">ID do perfil de usuário.</param>
    /// <response code="200">Perfil retornado com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Perfil não encontrado.</response>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileDto>> GetById(string id)
    {
        var profile = await _mediator.QueryAsync(new GetProfileByIdQuery(id));
        return OkMapOrNotFound<UserProfileDto>(profile, $"Perfil com ID '{id}' não foi encontrado.");
    }

    /// <summary>
    /// Cria e adiciona um novo perfil de usuário.
    /// </summary>
    /// <param name="profileDto">Dados do novo perfil.</param>
    /// <response code="201">Perfil criado com sucesso.</response>
    /// <response code="400">Dados inválidos fornecidos.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileDto>> Create(UserProfileDto profileDto)
    {
        var profile = Mapper.Map<UserProfile>(profileDto);
        var created = await _mediator.SendAsync(new CreateProfileCommand(profile));
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, Mapper.Map<UserProfileDto>(created));
    }

    /// <summary>
    /// Atualiza os dados de um perfil de usuário existente.
    /// </summary>
    /// <param name="id">ID do perfil a ser atualizado.</param>
    /// <param name="profileDto">Novos dados do perfil.</param>
    /// <response code="204">Perfil atualizado com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Perfil não encontrado.</response>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(string id, UserProfileDto profileDto)
    {
        var existing = await _mediator.QueryAsync(new GetProfileByIdQuery(id));
        if (existing is null)
        {
            throw new Exceptions.NotFoundException($"Perfil com ID '{id}' não foi encontrado para atualização.");
        }

        var profile = Mapper.Map<UserProfile>(profileDto);
        profile.Id = id;
        await _mediator.SendAsync(new UpdateProfileCommand(id, profile));
        return NoContent();
    }

    /// <summary>
    /// Remove um perfil de usuário por ID.
    /// </summary>
    /// <param name="id">ID do perfil a ser removido.</param>
    /// <response code="204">Perfil removido com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Perfil não encontrado.</response>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var existing = await _mediator.QueryAsync(new GetProfileByIdQuery(id));
        if (existing is null)
        {
            throw new Exceptions.NotFoundException($"Perfil com ID '{id}' não foi encontrado para exclusão.");
        }
        await _mediator.SendAsync(new DeleteProfileCommand(id));
        return NoContent();
    }
}
