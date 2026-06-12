using AutoMapper;
using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize]
public class ProfilesController : ControllerBase
{
    private readonly IProfileService _profileService;
    private readonly IMapper _mapper;

    public ProfilesController(
        IProfileService profileService,
        IMapper mapper)
    {
        _profileService = profileService;
        _mapper = mapper;
    }

    [HttpGet]
    public async Task<ActionResult<List<UserProfileDto>>> GetAll()
    {
        var profiles = await _profileService.GetAllAsync();
        return Ok(_mapper.Map<List<UserProfileDto>>(profiles));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<UserProfileDto>> GetById(string id)
    {
        var profile = await _profileService.GetByIdAsync(id);
        return profile is null ? NotFound() : Ok(_mapper.Map<UserProfileDto>(profile));
    }

    [HttpPost]
    public async Task<ActionResult<UserProfileDto>> Create(UserProfileDto profileDto)
    {
        var profile = _mapper.Map<UserProfile>(profileDto);
        var created = await _profileService.CreateAsync(profile);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, _mapper.Map<UserProfileDto>(created));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, UserProfileDto profileDto)
    {
        var existing = await _profileService.GetByIdAsync(id);
        if (existing is null) return NotFound();

        var profile = _mapper.Map<UserProfile>(profileDto);
        profile.Id = id;
        await _profileService.UpdateAsync(id, profile);
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        var existing = await _profileService.GetByIdAsync(id);
        if (existing is null) return NotFound();
        await _profileService.DeleteAsync(id);
        return NoContent();
    }
}
