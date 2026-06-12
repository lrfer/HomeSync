using AutoMapper;
using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Hubs;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;
using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Controllers;

public class PantryController : BaseApiController
{
    private readonly IPantryService _pantryService;
    private readonly IMapper _mapper;
    private readonly IHubContext<SyncHub> _hubContext;
    private readonly IRepository<User> _userRepository;
    private readonly IIAService _iaService;
    private readonly IUserContext _userContext;

    public PantryController(
        IPantryService pantryService,
        IMapper mapper,
        IHubContext<SyncHub> hubContext,
        IRepository<User> userRepository,
        IIAService iaService,
        IUserContext userContext)
    {
        _pantryService = pantryService;
        _mapper = mapper;
        _hubContext = hubContext;
        _userRepository = userRepository;
        _iaService = iaService;
        _userContext = userContext;
    }

    private async Task BroadcastChangeAsync()
    {
        var groupName = _userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(groupName))
        {
            await _hubContext.Clients.Group(groupName).SendAsync("PantryUpdated");
        }
    }

    [HttpGet]
    public async Task<ActionResult<List<PantryItemDto>>> GetAll()
    {
        var items = await _pantryService.GetAllAsync();
        return Ok(_mapper.Map<List<PantryItemDto>>(items));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<PantryItemDto>> GetById(string id)
    {
        var item = await _pantryService.GetByIdAsync(id);
        if (item is null) return NotFound();
        return Ok(_mapper.Map<PantryItemDto>(item));
    }

    [HttpGet("expiring")]
    public async Task<ActionResult<List<PantryItemDto>>> GetExpiring([FromQuery] int days = 3)
    {
        var items = await _pantryService.GetExpiringAsync(days);
        return Ok(_mapper.Map<List<PantryItemDto>>(items));
    }

    [HttpPost]
    public async Task<ActionResult<PantryItemDto>> Create(PantryItemDto itemDto)
    {
        var item = _mapper.Map<PantryItem>(itemDto);
        var created = await _pantryService.CreateAsync(item);
        
        await BroadcastChangeAsync();

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, _mapper.Map<PantryItemDto>(created));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, PantryItemDto itemDto)
    {
        var existing = await _pantryService.GetByIdAsync(id);
        if (existing is null) return NotFound();

        var item = _mapper.Map<PantryItem>(itemDto);
        item.Id = id;
        await _pantryService.UpdateAsync(id, item);

        await BroadcastChangeAsync();

        return NoContent();
    }

    [HttpPatch("{id}/deduct")]
    public async Task<IActionResult> Deduct(string id, [FromQuery] double quantity)
    {
        var existing = await _pantryService.GetByIdAsync(id);
        if (existing is null) return NotFound();
        await _pantryService.DeductQuantityAsync(id, quantity);

        await BroadcastChangeAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        var existing = await _pantryService.GetByIdAsync(id);
        if (existing is null) return NotFound();
        await _pantryService.DeleteAsync(id);

        await BroadcastChangeAsync();

        return NoContent();
    }

    [HttpPost("parse-product-ocr")]
    public async Task<IActionResult> ParseProductOcr([FromForm] IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest("Nenhum arquivo de imagem enviado.");
        }

        byte[] fileBytes;
        using (var ms = new MemoryStream())
        {
            await file.CopyToAsync(ms);
            fileBytes = ms.ToArray();
        }
        string base64Image = Convert.ToBase64String(fileBytes);

        var result = await _iaService.ParseProductOcrAsync(base64Image);

        return Ok(new { success = true, data = result });
    }
}
