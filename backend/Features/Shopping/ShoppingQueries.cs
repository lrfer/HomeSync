using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using HomeSync.Api.DTOs.Responses;
using Microsoft.EntityFrameworkCore;

namespace HomeSync.Api.Features.Shopping;

// --- Queries ---

public record GetShoppingItemsQuery : IQuery<List<ShoppingItem>>;

public record GetShoppingItemByIdQuery(string Id) : IQuery<ShoppingItem?>;

public record GetLastShoppingItemPriceQuery(string Name) : IQuery<double?>;

public record GetShoppingExpensesQuery(DateTime From, DateTime To) : IQuery<(double TotalSpent, List<ShoppingItem> Items)>;

public record GetFamilyAuditLogsQuery(string FamilyId) : IQuery<List<FamilyAuditLog>>;

public record GetShoppingSuggestionsQuery(string Query) : IQuery<List<SuggestionDto>>;

// --- Handlers ---

public class GetShoppingItemsQueryHandler : IQueryHandler<GetShoppingItemsQuery, List<ShoppingItem>>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IUserContext _userContext;

    public GetShoppingItemsQueryHandler(IRepository<ShoppingItem> shoppingItemRepository, IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _userContext = userContext;
    }

    public async Task<List<ShoppingItem>> HandleAsync(GetShoppingItemsQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var items = await _shoppingItemRepository.FindAsync(s => 
            string.IsNullOrEmpty(profileId) || s.ProfileId == profileId);
        return items.OrderBy(s => s.IsChecked).ThenByDescending(s => s.CreatedAt).ToList();
    }
}

public class GetShoppingItemByIdQueryHandler : IQueryHandler<GetShoppingItemByIdQuery, ShoppingItem?>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IUserContext _userContext;

    public GetShoppingItemByIdQueryHandler(IRepository<ShoppingItem> shoppingItemRepository, IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _userContext = userContext;
    }

    public async Task<ShoppingItem?> HandleAsync(GetShoppingItemByIdQuery query, CancellationToken cancellationToken = default)
    {
        var item = await _shoppingItemRepository.GetByIdAsync(query.Id);
        if (item == null) return null;

        var profileId = _userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(profileId) && item.ProfileId != profileId)
        {
            throw new Exceptions.ForbiddenException("Acesso negado: este item não pertence ao seu perfil.");
        }

        return item;
    }
}

public class GetLastShoppingItemPriceQueryHandler : IQueryHandler<GetLastShoppingItemPriceQuery, double?>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IRepository<PantryItem> _pantryItemRepository;
    private readonly IUserContext _userContext;

    public GetLastShoppingItemPriceQueryHandler(
        IRepository<ShoppingItem> shoppingItemRepository, 
        IRepository<PantryItem> pantryItemRepository, 
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _pantryItemRepository = pantryItemRepository;
        _userContext = userContext;
    }

    public async Task<double?> HandleAsync(GetLastShoppingItemPriceQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var cleanName = query.Name.ToLowerInvariant().Trim();

        var shoppingItems = await _shoppingItemRepository.FindAsync(s => 
            s.Name.ToLower() == cleanName && 
            s.Price != null && 
            s.IsChecked == true && 
            (string.IsNullOrEmpty(profileId) || s.ProfileId == profileId));
        
        var lastShopping = shoppingItems.OrderByDescending(s => s.CheckedAt).FirstOrDefault();
        if (lastShopping != null) return lastShopping.Price;

        var pantryItems = await _pantryItemRepository.FindAsync(p => 
            p.Name.ToLower() == cleanName && 
            p.Price != null && 
            (string.IsNullOrEmpty(profileId) || p.ProfileId == profileId));

        var lastPantry = pantryItems.OrderByDescending(p => p.UpdatedAt).FirstOrDefault();
        return lastPantry?.Price;
    }
}

public class GetShoppingExpensesQueryHandler : IQueryHandler<GetShoppingExpensesQuery, (double TotalSpent, List<ShoppingItem> Items)>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IUserContext _userContext;

    public GetShoppingExpensesQueryHandler(IRepository<ShoppingItem> shoppingItemRepository, IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _userContext = userContext;
    }

    public async Task<(double TotalSpent, List<ShoppingItem> Items)> HandleAsync(GetShoppingExpensesQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var start = DateTime.SpecifyKind(query.From.Date, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(query.To.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);

        var items = await _shoppingItemRepository.FindAsync(s => 
            s.CheckedAt >= start && 
            s.CheckedAt <= end && 
            s.IsChecked == true && 
            (string.IsNullOrEmpty(profileId) || s.ProfileId == profileId));

        var sortedItems = items.OrderByDescending(s => s.CheckedAt).ToList();
        var total = sortedItems.Sum(i => (i.Price ?? 0) * i.Quantity);

        return (total, sortedItems);
    }
}

public class GetFamilyAuditLogsQueryHandler : IQueryHandler<GetFamilyAuditLogsQuery, List<FamilyAuditLog>>
{
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;

    public GetFamilyAuditLogsQueryHandler(IRepository<FamilyAuditLog> auditLogRepository)
    {
        _auditLogRepository = auditLogRepository;
    }

    public async Task<List<FamilyAuditLog>> HandleAsync(GetFamilyAuditLogsQuery query, CancellationToken cancellationToken = default)
    {
        return await _auditLogRepository.FindAsync(l => l.FamilyId == query.FamilyId);
    }
}

public class GetShoppingSuggestionsQueryHandler : IQueryHandler<GetShoppingSuggestionsQuery, List<SuggestionDto>>
{
    private readonly HomeSync.Api.Repositories.Sqlite.AppDbContext _dbContext;
    private readonly IUserContext _userContext;

    public GetShoppingSuggestionsQueryHandler(
        HomeSync.Api.Repositories.Sqlite.AppDbContext dbContext,
        IUserContext userContext)
    {
        _dbContext = dbContext;
        _userContext = userContext;
    }

    public async Task<List<SuggestionDto>> HandleAsync(GetShoppingSuggestionsQuery query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(query.Query) || query.Query.Trim().Length < 2)
        {
            return new List<SuggestionDto>();
        }

        var queryClean = query.Query.Trim().ToLowerInvariant();
        var activeProfileId = _userContext.ActiveProfileId;

        // Estrutura para rastrear pontuações de relevância
        var scores = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        void AddScore(string name, double score)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            var norm = name.Trim();
            if (norm.ToLowerInvariant().Contains(queryClean))
            {
                if (scores.ContainsKey(norm))
                {
                    scores[norm] += score;
                }
                else
                {
                    scores[norm] = score;
                }
            }
        }

        var now = DateTime.UtcNow;

        // 1. Catálogo local de IngredientesBases e Sinonimos
        var baseIngredients = _dbContext.IngredientesBases
            .Where(i => i.Name.ToLower().Contains(queryClean))
            .ToList();
        foreach (var i in baseIngredients)
        {
            AddScore(i.Name, 100.0 + (i.FrequenciaUso * 10.0));
        }

        var synonyms = _dbContext.Sinonimos
            .Include(s => s.IngredienteBase)
            .Where(s => s.Termo.ToLower().Contains(queryClean))
            .ToList();
        foreach (var s in synonyms)
        {
            if (s.IngredienteBase != null)
            {
                AddScore(s.IngredienteBase.Name, 80.0 + (s.IngredienteBase.FrequenciaUso * 10.0));
            }
        }

        // 2. Histórico de compras (PurchaseHistories) - Peso maior, amortecido por recência (time-decay)
        var histories = _dbContext.PurchaseHistories
            .Where(h => h.ProfileId == activeProfileId && h.Name.ToLower().Contains(queryClean))
            .Select(h => new { h.Name, h.TimesBought, h.LastBoughtAt })
            .ToList();
        foreach (var h in histories)
        {
            double days = (now - h.LastBoughtAt.ToUniversalTime()).TotalDays;
            days = Math.Max(0.0, days);
            double recencyWeight = 15.0 / (1.0 + days);
            double freqWeight = h.TimesBought * 5.0;
            AddScore(h.Name, freqWeight + recencyWeight);
        }

        // 3. Itens na lista de compras (ShoppingItems) - peso médio amortecido por data
        var shoppingItems = _dbContext.ShoppingItems
            .Where(s => s.ProfileId == activeProfileId && s.Name.ToLower().Contains(queryClean))
            .Select(s => new { s.Name, s.CreatedAt })
            .ToList();
        foreach (var s in shoppingItems)
        {
            double days = (now - s.CreatedAt.ToUniversalTime()).TotalDays;
            days = Math.Max(0.0, days);
            AddScore(s.Name, 5.0 / (1.0 + days));
        }

        // 4. Itens na dispensa (PantryItems) - peso médio amortecido por data
        var pantryItems = _dbContext.PantryItems
            .Where(p => p.ProfileId == activeProfileId && p.Name.ToLower().Contains(queryClean))
            .Select(p => new { p.Name, p.UpdatedAt })
            .ToList();
        foreach (var p in pantryItems)
        {
            var updatedAt = p.UpdatedAt;
            double days = (now - updatedAt.ToUniversalTime()).TotalDays;
            days = Math.Max(0.0, days);
            AddScore(p.Name, 5.0 / (1.0 + days));
        }

        // 5. Nomes de receitas (Recipes) - peso fixo baixo
        var recipeTitles = _dbContext.Recipes
            .Where(r => r.ProfileId == activeProfileId && r.Title.ToLower().Contains(queryClean))
            .Select(r => r.Title)
            .ToList();
        foreach (var title in recipeTitles)
        {
            AddScore(title, 2.0);
        }

        // 6. Catálogos do SQLite local e global
        var localComerciaisList = _dbContext.ProdutosComerciais
            .Where(p => p.Name.ToLower().Contains(queryClean))
            .Select(p => p.Name)
            .ToList();
        foreach (var name in localComerciaisList)
        {
            AddScore(name, 0.1);
        }

        var globalProductsList = _dbContext.GlobalProducts
            .Where(g => g.Name.ToLower().Contains(queryClean))
            .Select(g => g.Name)
            .ToList();
        foreach (var name in globalProductsList)
        {
            AddScore(name, 0.1);
        }

        // Carrega todos os IngredientesBases relevantes do banco para resolver unidades padrão em memória
        var allIngredients = _dbContext.IngredientesBases.ToList();

        // Processamento final das sugestões
        var sortedSuggestions = scores.Keys
            .Select(name => {
                var norm = name.ToLowerInvariant();
                var index = norm.IndexOf(queryClean);
                
                double matchBonus = 0.0;
                if (index == 0)
                {
                    matchBonus = 1000.0; // Começa exatamente com a busca
                }
                else if (index > 0 && norm[index - 1] == ' ')
                {
                    matchBonus = 500.0;  // Começa no início de uma palavra interna
                }
                else
                {
                    matchBonus = 100.0;  // Contido no meio
                }

                // Penalidade por comprimento
                double lengthPenalty = name.Length * 0.5;

                // Tenta associar a unidade padrão se existir o IngredienteBase
                var matchingIngredient = allIngredients.FirstOrDefault(i => i.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                var unit = matchingIngredient?.UnidadePadrao;

                return new
                {
                    Name = name,
                    Unit = unit,
                    TotalScore = matchBonus + scores[name] - lengthPenalty
                };
            })
            .OrderByDescending(x => x.TotalScore)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => new SuggestionDto(x.Name, x.Unit))
            .Take(10)
            .ToList();

        return sortedSuggestions;
    }
}
