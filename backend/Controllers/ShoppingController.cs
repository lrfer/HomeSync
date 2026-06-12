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
using System.Text;
using System.Net.Http.Headers;
using MongoDB.Driver;
using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Controllers;

public class ShoppingController : BaseApiController
{
    private readonly IShoppingService _shoppingService;
    private readonly IMapper _mapper;
    private readonly IHubContext<SyncHub> _hubContext;
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly IIAService _iaService;
    private readonly IUserContext _userContext;

    public ShoppingController(
        IShoppingService shoppingService,
        IMapper mapper,
        IHubContext<SyncHub> hubContext,
        IRepository<FamilyAuditLog> auditLogRepository,
        IIAService iaService,
        IUserContext userContext)
    {
        _shoppingService = shoppingService;
        _mapper = mapper;
        _hubContext = hubContext;
        _auditLogRepository = auditLogRepository;
        _iaService = iaService;
        _userContext = userContext;
    }



    private async Task BroadcastChangeAsync()
    {
        var groupName = _userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(groupName))
        {
            await _hubContext.Clients.Group(groupName).SendAsync("ShoppingUpdated");
        }
    }

    private async Task LogActivityAsync(string action)
    {
        try
        {
            var familyId = _userContext.FamilyId;
            var userId = _userContext.UserId;
            var userName = _userContext.UserName;
            var userEmail = _userContext.UserEmail;

            string famId = !string.IsNullOrEmpty(familyId) ? familyId : userId ?? string.Empty;
            if (!string.IsNullOrEmpty(famId) && !string.IsNullOrEmpty(userId))
            {
                await _auditLogRepository.CreateAsync(new FamilyAuditLog
                {
                    FamilyId = famId,
                    UserId = userId,
                    UserName = userName ?? userEmail ?? "Usuário",
                    Action = action,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Erro ao gravar log de auditoria familiar: {ex.Message}");
        }
    }

    [HttpGet]
    public async Task<ActionResult<List<ShoppingItemDto>>> GetAll()
    {
        var items = await _shoppingService.GetAllAsync();
        return Ok(_mapper.Map<List<ShoppingItemDto>>(items));
    }

    [HttpPost]
    public async Task<ActionResult<ShoppingItemDto>> Create(ShoppingItemDto itemDto)
    {
        var item = _mapper.Map<ShoppingItem>(itemDto);
        var created = await _shoppingService.CreateAsync(item);

        await BroadcastChangeAsync();
        await LogActivityAsync($"adicionou o item '{created.Name}' ({created.Quantity} {created.Unit})");

        return CreatedAtAction(nameof(GetAll), new { }, _mapper.Map<ShoppingItemDto>(created));
    }

    [HttpPost("batch")]
    public async Task<IActionResult> CreateBatch(List<ShoppingItemDto> itemDtos)
    {
        if (itemDtos == null || itemDtos.Count == 0) return BadRequest("Nenhum item enviado.");
        
        var items = _mapper.Map<List<ShoppingItem>>(itemDtos);
        await _shoppingService.CreateBatchAsync(items);

        await BroadcastChangeAsync();
        await LogActivityAsync($"adicionou {items.Count} itens via importação");

        return NoContent();
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, ShoppingItemDto itemDto)
    {
        var existing = await _shoppingService.GetByIdAsync(id);
        if (existing is null) return NotFound();

        var item = _mapper.Map<ShoppingItem>(itemDto);
        item.Id = id;
        
        // Se mudou de não marcado para marcado, preenche CheckedAt
        if (item.IsChecked && !existing.IsChecked)
        {
            item.CheckedAt = DateTime.UtcNow;
            await LogActivityAsync($"marcou como comprado o item '{item.Name}'");
        }
        else if (!item.IsChecked && existing.IsChecked)
        {
            item.CheckedAt = null;
            await LogActivityAsync($"desmarcou o item '{item.Name}'");
        }
        else
        {
            await LogActivityAsync($"editou o item '{item.Name}'");
        }

        await _shoppingService.UpdateAsync(id, item);

        await BroadcastChangeAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        var existing = await _shoppingService.GetByIdAsync(id);
        if (existing is null) return NotFound();

        await _shoppingService.DeleteAsync(id);

        await BroadcastChangeAsync();
        await LogActivityAsync($"excluiu o item '{existing.Name}'");

        return NoContent();
    }

    [HttpGet("last-price")]
    public async Task<ActionResult<double?>> GetLastPrice([FromQuery] string name)
    {
        var price = await _shoppingService.GetLastPriceAsync(name);
        return Ok(price);
    }

    [HttpGet("expenses")]
    public async Task<IActionResult> GetExpenses([FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var result = await _shoppingService.GetExpensesAsync(from, to);
        return Ok(new
        {
            totalSpent = result.TotalSpent,
            items = _mapper.Map<List<ShoppingItemDto>>(result.Items)
        });
    }

    [HttpDelete("completed")]
    public async Task<IActionResult> ClearCompleted()
    {
        await _shoppingService.ClearCompletedAsync();
        await BroadcastChangeAsync();
        await LogActivityAsync("limpou os itens marcados da lista de compras");
        return NoContent();
    }

    [HttpGet("family-logs")]
    public async Task<IActionResult> GetFamilyLogs([FromQuery] string familyId)
    {
        if (string.IsNullOrEmpty(familyId))
        {
            return BadRequest("ID da família é obrigatório.");
        }

        var builder = Builders<FamilyAuditLog>.Filter;
        var filter = builder.Eq(l => l.FamilyId, familyId);
        
        var logs = await _auditLogRepository.FindAsync(filter);
        var sorted = logs.OrderByDescending(l => l.CreatedAt).Take(50).ToList();
        return Ok(sorted);
    }

    [HttpPost("parse-receipt-ocr")]
    public async Task<IActionResult> ParseReceiptOcr([FromForm] IFormFile file)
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

        var parsedItems = await _iaService.ParseReceiptOcrAsync(base64Image);
        double total = 0;

        foreach (var item in parsedItems)
        {
            total += item.Price * item.Quantity;
        }

        return Ok(new
        {
            success = true,
            total = total,
            items = parsedItems
        });
    }
}
