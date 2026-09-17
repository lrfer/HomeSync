using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping.Services;

/// <summary>Uma linha a entrar na despensa (vinda da lista finalizada ou de uma nota fiscal).</summary>
public record RestockLine(string Name, double Quantity, string Unit, decimal? Price, string? Type);

/// <summary>
/// Abastece a despensa a partir de itens comprados. Um lugar só para as regras que antes viviam
/// no <c>FinishShoppingListCommand</c> (e faltavam no import de nota):
/// mescla por nome (case-insensitive), CONVERTE unidade quando o item já existe em outra
/// (500 g + 1 kg dava 501), normaliza a unidade ("un" da lista vs "unidade" da despensa) e
/// respeita o tipo (limpeza/higiene) em vez de cadastrar tudo como alimento.
/// </summary>
public interface IPantryRestockService
{
    Task RestockAsync(string? profileId, IEnumerable<RestockLine> lines, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inverso do reabastecimento: dá baixa (com conversão de unidade, sem ficar negativo) — usado
    /// quando a conciliação da nota mostra que um item NÃO foi comprado, ou foi em menor quantidade.
    /// Item que não existe na despensa é ignorado.
    /// </summary>
    Task DeductAsync(string? profileId, IEnumerable<RestockLine> lines, CancellationToken cancellationToken = default);
}

public class PantryRestockService : IPantryRestockService
{
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IUnitConverterService _unitConverter;

    public PantryRestockService(IRepository<PantryItem> pantryRepository, IUnitConverterService unitConverter)
    {
        _pantryRepository = pantryRepository;
        _unitConverter = unitConverter;
    }

    /// <summary>
    /// Unidade canônica da despensa. A lista de compras fala "un", a despensa e as receitas
    /// falam "unidade" — sem isto o mesmo produto acabava com duas grafias.
    /// </summary>
    public static string NormalizeUnit(string? unit)
    {
        var u = (unit ?? string.Empty).Trim();
        if (u.Length == 0) return "unidade";
        switch (u.ToLowerInvariant())
        {
            case "un":
            case "und":
            case "unid":
            case "unidade":
            case "unidades":
            case "unit":
            case "units":
            case "pc":
            case "pç":
            case "pcs":
                return "unidade";
            case "l":
            case "lt":
            case "litro":
            case "litros":
                return "L";
            case "ml":
                return "ml";
            case "g":
            case "gr":
            case "grama":
            case "gramas":
                return "g";
            case "kg":
            case "kilo":
            case "quilo":
            case "kilos":
            case "quilos":
                return "kg";
            default:
                return u;
        }
    }

    public async Task RestockAsync(string? profileId, IEnumerable<RestockLine> lines, CancellationToken cancellationToken = default)
    {
        // Itens criados NESTA chamada: o repositório consulta o banco, que ainda não enxerga o
        // que está só no ChangeTracker — duas linhas "arroz" na mesma nota criariam dois itens.
        var createdInThisCall = new Dictionary<string, PantryItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in lines)
        {
            var name = (line.Name ?? string.Empty).Trim();
            if (name.Length == 0 || line.Quantity <= 0) continue;

            var nameLower = name.ToLowerInvariant();
            var unit = NormalizeUnit(line.Unit);

            if (!createdInThisCall.TryGetValue(nameLower, out var existing))
            {
                existing = await _pantryRepository.FindOneAsync(p =>
                    p.ProfileId == profileId && p.Name.ToLower().Trim() == nameLower, cancellationToken);
            }

            if (existing != null)
            {
                var existingUnit = NormalizeUnit(existing.Unit);
                double quantityToAdd = line.Quantity;
                if (!string.Equals(existingUnit, unit, StringComparison.OrdinalIgnoreCase))
                {
                    quantityToAdd = SafeConvert(name, line.Quantity, unit, existingUnit);
                }

                existing.Quantity += quantityToAdd;
                if (line.Price.HasValue && line.Price > 0)
                    existing.Price = line.Price;
                existing.UpdatedAt = DateTime.UtcNow;
                _pantryRepository.Update(existing.Id!, existing);
            }
            else
            {
                var newPantryItem = new PantryItem
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = name,
                    Quantity = line.Quantity,
                    Unit = unit,
                    Price = line.Price,
                    Type = string.IsNullOrWhiteSpace(line.Type) ? "Food" : line.Type!,
                    ProfileId = profileId,
                    ExpirationDate = null,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                };
                await _pantryRepository.CreateAsync(newPantryItem, cancellationToken);
                createdInThisCall[nameLower] = newPantryItem;
            }
        }
    }

    public async Task DeductAsync(string? profileId, IEnumerable<RestockLine> lines, CancellationToken cancellationToken = default)
    {
        foreach (var line in lines)
        {
            var name = (line.Name ?? string.Empty).Trim();
            if (name.Length == 0 || line.Quantity <= 0) continue;

            var nameLower = name.ToLowerInvariant();
            var existing = await _pantryRepository.FindOneAsync(p =>
                p.ProfileId == profileId && p.Name.ToLower().Trim() == nameLower, cancellationToken);
            if (existing == null) continue;

            var unit = NormalizeUnit(line.Unit);
            var existingUnit = NormalizeUnit(existing.Unit);
            double quantityToDeduct = string.Equals(existingUnit, unit, StringComparison.OrdinalIgnoreCase)
                ? line.Quantity
                : SafeConvert(name, line.Quantity, unit, existingUnit);

            // DeductQuantity trava no zero e atualiza UpdatedAt.
            existing.DeductQuantity(quantityToDeduct);
            _pantryRepository.Update(existing.Id!, existing);
        }
    }

    private double SafeConvert(string name, double quantity, string fromUnit, string toUnit)
    {
        try
        {
            var converted = _unitConverter.Convert(name, quantity, fromUnit, toUnit);
            return double.IsFinite(converted) && converted > 0 ? converted : quantity;
        }
        catch
        {
            // Unidades incompatíveis (ex.: "unidade" → "g" sem densidade): melhor somar o número
            // cru do que perder a entrada.
            return quantity;
        }
    }
}

/// <summary>Deduz o tipo de item da despensa pelo nome das tags da lista (ou da nota).</summary>
public static class PantryTypeHeuristics
{
    public static string? FromTagNames(IEnumerable<string?> tagNames)
    {
        foreach (var raw in tagNames)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var n = raw.ToLowerInvariant();
            if (n.Contains("limpeza") || n.Contains("cleaning")) return "Cleaning";
            if (n.Contains("higiene") || n.Contains("hygiene")) return "Hygiene";
        }
        return null;
    }
}
