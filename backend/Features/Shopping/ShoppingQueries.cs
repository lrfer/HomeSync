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

public record GetLastShoppingItemPriceQuery(string Name) : IQuery<decimal?>;

public record GetShoppingExpensesQuery(DateTime From, DateTime To) : IQuery<ExpensesResult>;

/// <summary>
/// Gastos do período, lidos dos registros de compra. <paramref name="UnplannedSpent"/> é a
/// parcela comprada FORA da lista — vem de graça do <c>WasPlanned</c>.
/// </summary>
public record ExpensesResult(double TotalSpent, double UnplannedSpent, List<PurchaseRecord> Records);

/// <summary>Registros de compra do período, do mais recente para o mais antigo (aba Compras).</summary>
public record GetPurchaseRecordsQuery(DateTime From, DateTime To) : IQuery<List<PurchaseRecord>>;

public record GetFamilyAuditLogsQuery(string FamilyId) : IQuery<List<FamilyAuditLog>>;

public record GetShoppingSuggestionsQuery(string Query) : IQuery<List<SuggestionDto>>;

/// <summary>
/// Sugestões proativas de recompra baseadas em histórico, excluindo itens já na lista ativa.
/// </summary>
/// <param name="Limit">Número máximo de sugestões (padrão 15).</param>
public record GetSmartShoppingSuggestionsQuery(int Limit = 15) : IQuery<List<SmartShoppingSuggestionDto>>;

/// <summary>
/// Total gasto por mês nos últimos <paramref name="Months"/> meses, ordenado cronologicamente.
/// </summary>
public record GetMonthlyExpensesQuery(int Months = 6) : IQuery<List<MonthlyExpenseDto>>;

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
        var items = await _shoppingItemRepository.FindReadOnlyAsync(s => 
            string.IsNullOrEmpty(profileId) || s.ProfileId == profileId, cancellationToken);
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
        var item = await _shoppingItemRepository.GetByIdAsync(query.Id, cancellationToken);
        if (item == null) return null;

        var profileId = _userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(profileId) && item.ProfileId != profileId)
        {
            throw new Exceptions.ForbiddenException("error.accessDeniedNotYourProfile");
        }

        return item;
    }
}

public class GetLastShoppingItemPriceQueryHandler : IQueryHandler<GetLastShoppingItemPriceQuery, decimal?>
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

    public async Task<decimal?> HandleAsync(GetLastShoppingItemPriceQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var cleanName = query.Name.ToLowerInvariant().Trim();

        var shoppingItems = await _shoppingItemRepository.FindReadOnlyAsync(s => 
            s.Name.ToLower() == cleanName && 
            s.Price != null && 
            s.IsChecked == true && 
            (string.IsNullOrEmpty(profileId) || s.ProfileId == profileId), cancellationToken);
        
        var lastShopping = shoppingItems.OrderByDescending(s => s.CheckedAt).FirstOrDefault();
        if (lastShopping != null) return lastShopping.Price;

        var pantryItems = await _pantryItemRepository.FindReadOnlyAsync(p => 
            p.Name.ToLower() == cleanName && 
            p.Price != null && 
            (string.IsNullOrEmpty(profileId) || p.ProfileId == profileId), cancellationToken);

        var lastPantry = pantryItems.OrderByDescending(p => p.UpdatedAt).FirstOrDefault();
        return lastPantry?.Price;
    }
}

/// <summary>
/// Gastos do período. Lê de <see cref="PurchaseRecord"/> — antes lia dos ShoppingItems marcados,
/// que a finalização apagava: o gráfico de gastos zerava junto com a lista.
/// </summary>
public class GetShoppingExpensesQueryHandler : IQueryHandler<GetShoppingExpensesQuery, ExpensesResult>
{
    private readonly IRepository<PurchaseRecord> _purchaseRecordRepository;
    private readonly IUserContext _userContext;

    public GetShoppingExpensesQueryHandler(IRepository<PurchaseRecord> purchaseRecordRepository, IUserContext userContext)
    {
        _purchaseRecordRepository = purchaseRecordRepository;
        _userContext = userContext;
    }

    public async Task<ExpensesResult> HandleAsync(GetShoppingExpensesQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var start = DateTime.SpecifyKind(query.From.Date, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(query.To.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);

        var records = await _purchaseRecordRepository.FindReadOnlyAsync(r =>
            r.PurchasedAt >= start &&
            r.PurchasedAt <= end &&
            (string.IsNullOrEmpty(profileId) || r.ProfileId == profileId), cancellationToken);

        var sorted = records.OrderByDescending(r => r.PurchasedAt).ToList();
        var total = sorted.Sum(r => r.TotalSpent);
        var unplanned = sorted
            .SelectMany(r => r.Items)
            .Where(i => !i.WasPlanned)
            .Sum(i => (double)(i.Price ?? 0m) * i.Quantity);

        return new ExpensesResult(total, unplanned, sorted);
    }
}

public class GetPurchaseRecordsQueryHandler : IQueryHandler<GetPurchaseRecordsQuery, List<PurchaseRecord>>
{
    private readonly IRepository<PurchaseRecord> _purchaseRecordRepository;
    private readonly IUserContext _userContext;

    public GetPurchaseRecordsQueryHandler(IRepository<PurchaseRecord> purchaseRecordRepository, IUserContext userContext)
    {
        _purchaseRecordRepository = purchaseRecordRepository;
        _userContext = userContext;
    }

    public async Task<List<PurchaseRecord>> HandleAsync(GetPurchaseRecordsQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var start = DateTime.SpecifyKind(query.From.Date, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(query.To.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);

        var records = await _purchaseRecordRepository.FindReadOnlyAsync(r =>
            r.PurchasedAt >= start &&
            r.PurchasedAt <= end &&
            (string.IsNullOrEmpty(profileId) || r.ProfileId == profileId), cancellationToken);

        return records.OrderByDescending(r => r.PurchasedAt).ToList();
    }
}

public class GetFamilyAuditLogsQueryHandler : IQueryHandler<GetFamilyAuditLogsQuery, List<FamilyAuditLog>>
{
    private readonly AppDbContext _dbContext;

    public GetFamilyAuditLogsQueryHandler(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<FamilyAuditLog>> HandleAsync(GetFamilyAuditLogsQuery query, CancellationToken cancellationToken = default)
    {
        return await _dbContext.FamilyAuditLogs
            .AsNoTracking()
            .Where(l => l.FamilyId == query.FamilyId)
            .OrderByDescending(l => l.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);
    }
}

public class GetShoppingSuggestionsQueryHandler : IQueryHandler<GetShoppingSuggestionsQuery, List<SuggestionDto>>
{
    private readonly AppDbContext _dbContext;
    private readonly IUserContext _userContext;

    public GetShoppingSuggestionsQueryHandler(
        AppDbContext dbContext,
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

        // 1. Catálogo local de ingredientes e sinônimos
        var baseIngredients = await _dbContext.BaseIngredients
            .AsNoTracking()
            .Where(i => i.Name.ToLower().Contains(queryClean))
            .ToListAsync(cancellationToken);
        foreach (var i in baseIngredients)
        {
            AddScore(i.Name, 100.0 + (i.UsageFrequency * 10.0));
        }

        var synonyms = await _dbContext.Synonyms
            .AsNoTracking()
            .Include(s => s.BaseIngredient)
            .Where(s => s.Term.ToLower().Contains(queryClean))
            .ToListAsync(cancellationToken);
        foreach (var s in synonyms)
        {
            if (s.BaseIngredient != null)
            {
                AddScore(s.BaseIngredient.Name, 80.0 + (s.BaseIngredient.UsageFrequency * 10.0));
            }
        }

        // 2. Histórico de compras (PurchaseHistories) - Peso maior, amortecido por recência (time-decay)
        var histories = await _dbContext.PurchaseHistories
            .Where(h => h.ProfileId == activeProfileId && h.Name.ToLower().Contains(queryClean))
            .Select(h => new { h.Name, h.TimesBought, h.LastBoughtAt })
            .ToListAsync(cancellationToken);
        foreach (var h in histories)
        {
            double days = (now - h.LastBoughtAt.ToUniversalTime()).TotalDays;
            days = Math.Max(0.0, days);
            double recencyWeight = 15.0 / (1.0 + days);
            double freqWeight = h.TimesBought * 5.0;
            AddScore(h.Name, freqWeight + recencyWeight);
        }

        // 3. Itens na lista de compras (ShoppingItems) - peso médio amortecido por data
        var shoppingItems = await _dbContext.ShoppingItems
            .Where(s => s.ProfileId == activeProfileId && s.Name.ToLower().Contains(queryClean))
            .Select(s => new { s.Name, s.CreatedAt })
            .ToListAsync(cancellationToken);
        foreach (var s in shoppingItems)
        {
            double days = (now - s.CreatedAt.ToUniversalTime()).TotalDays;
            days = Math.Max(0.0, days);
            AddScore(s.Name, 5.0 / (1.0 + days));
        }

        // 4. Itens na dispensa (PantryItems) - peso médio amortecido por data
        var pantryItems = await _dbContext.PantryItems
            .Where(p => p.ProfileId == activeProfileId && p.Name.ToLower().Contains(queryClean))
            .Select(p => new { p.Name, p.UpdatedAt })
            .ToListAsync(cancellationToken);
        foreach (var p in pantryItems)
        {
            var updatedAt = p.UpdatedAt;
            double days = (now - updatedAt.ToUniversalTime()).TotalDays;
            days = Math.Max(0.0, days);
            AddScore(p.Name, 5.0 / (1.0 + days));
        }

        // 5. Nomes de receitas (Recipes) - peso fixo baixo
        var recipeTitles = await _dbContext.Recipes
            .Where(r => r.ProfileId == activeProfileId && r.Title.ToLower().Contains(queryClean))
            .Select(r => r.Title)
            .ToListAsync(cancellationToken);
        foreach (var title in recipeTitles)
        {
            AddScore(title, 2.0);
        }

        // 6. Catálogos local e global de produtos — com limite: crescem via crowdsource e uma
        // busca curta ("ar") materializaria milhares de linhas por tecla (R19-B2). O peso dessas
        // fontes é o menor (0.1), então truncar não distorce o ranking.
        var localComerciaisList = await _dbContext.CommercialProducts
            .Where(p => p.Name.ToLower().Contains(queryClean))
            .Select(p => p.Name)
            .Take(50)
            .ToListAsync(cancellationToken);
        foreach (var name in localComerciaisList)
        {
            AddScore(name, 0.1);
        }

        var globalProductsList = await _dbContext.GlobalProducts
            .Where(g => g.Name.ToLower().Contains(queryClean))
            .Select(g => g.Name)
            .Take(50)
            .ToListAsync(cancellationToken);
        foreach (var name in globalProductsList)
        {
            AddScore(name, 0.1);
        }

        // Unidade padrão por nome — resolvida a partir do catálogo JÁ filtrado (`baseIngredients`).
        // Todo nome pontuado contém `queryClean` (garantido por AddScore); logo, qualquer
        // BaseIngredient cujo Name seja uma sugestão também contém `queryClean` e já está em
        // `baseIngredients`. Evita carregar a tabela INTEIRA de ingredientes a cada tecla.
        var unitByName = baseIngredients
            .GroupBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().DefaultUnit, StringComparer.OrdinalIgnoreCase);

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
                unitByName.TryGetValue(name, out var unit);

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

public class GetSmartShoppingSuggestionsQueryHandler
    : IQueryHandler<GetSmartShoppingSuggestionsQuery, List<SmartShoppingSuggestionDto>>
{
    private readonly AppDbContext _db;
    private readonly IUserContext _userContext;

    public GetSmartShoppingSuggestionsQueryHandler(
        AppDbContext db,
        IUserContext userContext)
    {
        _db = db;
        _userContext = userContext;
    }

    public async Task<List<SmartShoppingSuggestionDto>> HandleAsync(
        GetSmartShoppingSuggestionsQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var now = DateTime.UtcNow;

        // 1. Buscar histórico de compras do perfil
        var histories = await _db.PurchaseHistories
            .AsNoTracking()
            .Where(h => h.ProfileId == profileId)
            .ToListAsync(cancellationToken);

        if (histories.Count == 0) return new List<SmartShoppingSuggestionDto>();

        // 2. Nomes já presentes na lista ativa (não marcados)
        var activeItemNames = await _db.ShoppingItems
            .Where(s => s.ProfileId == profileId && !s.IsChecked)
            .Select(s => s.Name.ToLower())
            .ToListAsync(cancellationToken);
        var activeSet = new HashSet<string>(activeItemNames, StringComparer.OrdinalIgnoreCase);

        // 3. Último preço e unidade por item (de compras concluídas)
        var priceByName = await _db.ShoppingItems
            .Where(s => s.ProfileId == profileId && s.IsChecked && s.Price != null)
            .GroupBy(s => s.Name.ToLower())
            .Select(g => new
            {
                Name = g.Key,
                Price = g.OrderByDescending(s => s.CheckedAt).Select(s => s.Price).FirstOrDefault(),
                Unit  = g.OrderByDescending(s => s.CheckedAt).Select(s => s.Unit).FirstOrDefault()
            })
            .ToListAsync(cancellationToken);
        var priceMap = priceByName.ToDictionary(p => p.Name, p => (p.Price, p.Unit), StringComparer.OrdinalIgnoreCase);

        // 4. Score: frequência × peso de recência exponencial (decaimento em 30 dias)
        var ranked = histories
            .Where(h => !activeSet.Contains(h.Name))
            .Select(h =>
            {
                double daysSince = Math.Max(0, (now - h.LastBoughtAt.ToUniversalTime()).TotalDays);
                double score = h.TimesBought * Math.Exp(-daysSince / 30.0);
                priceMap.TryGetValue(h.Name, out var priceInfo);
                return (h, daysSince, score, priceInfo);
            })
            .OrderByDescending(x => x.score)
            .Take(query.Limit)
            .Select(x => new SmartShoppingSuggestionDto
            {
                Name = x.h.Name,
                TimesBought = x.h.TimesBought,
                LastBoughtAt = x.h.LastBoughtAt,
                DaysSinceLastBought = (int)Math.Round(x.daysSince),
                EstimatedPrice = x.priceInfo.Price,
                Unit = x.priceInfo.Unit ?? "un"
            })
            .ToList();

        return ranked;
    }
}

public class GetMonthlyExpensesQueryHandler
    : IQueryHandler<GetMonthlyExpensesQuery, List<MonthlyExpenseDto>>
{
    private readonly IRepository<PurchaseRecord> _purchaseRecordRepo;
    private readonly IUserContext _userContext;

    public GetMonthlyExpensesQueryHandler(
        IRepository<PurchaseRecord> purchaseRecordRepo,
        IUserContext userContext)
    {
        _purchaseRecordRepo = purchaseRecordRepo;
        _userContext = userContext;
    }

    public async Task<List<MonthlyExpenseDto>> HandleAsync(
        GetMonthlyExpensesQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var months = Math.Clamp(query.Months, 1, 24);
        var cutoff = DateTime.UtcNow.AddMonths(-months + 1);
        var startOfCutoff = new DateTime(cutoff.Year, cutoff.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var records = await _purchaseRecordRepo.FindReadOnlyAsync(r =>
            r.PurchasedAt >= startOfCutoff &&
            (string.IsNullOrEmpty(profileId) || r.ProfileId == profileId), cancellationToken);

        // Construir série completa dos últimos N meses (incluindo meses sem compras = 0)
        var now = DateTime.UtcNow;
        var result = new List<MonthlyExpenseDto>();

        for (int i = months - 1; i >= 0; i--)
        {
            var refDate = now.AddMonths(-i);
            int year = refDate.Year;
            int month = refDate.Month;

            var monthRecords = records.Where(r =>
                r.PurchasedAt.Year == year &&
                r.PurchasedAt.Month == month).ToList();

            result.Add(new MonthlyExpenseDto
            {
                Label = refDate.ToString("MMM/yy", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")),
                Year = year,
                Month = month,
                TotalSpent = Math.Round(monthRecords.Sum(r => r.TotalSpent), 2),
                ItemCount = monthRecords.Sum(r => r.Items.Count)
            });
        }

        return result;
    }
}
