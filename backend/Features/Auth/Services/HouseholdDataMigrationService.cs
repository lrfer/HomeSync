using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Features.Auth.Services;

/// <summary>
/// Move os ativos COMPARTILHADOS de uma casa para outra (re-carimba o <c>ProfileId</c>).
///
/// R22: <c>ProfileId</c> = <c>FamilyId ?? UserId</c>, então ele MUDA quando a pessoa entra ou sai
/// de uma família — mas nenhum dos comandos de família migrava dado algum, só viravam a chave
/// <c>User.FamilyId</c>. O resultado eram dois furos:
///
///  1. Entrar numa família fazia as receitas/despensa criadas antes SUMIREM da tela (as queries
///     passam a filtrar por FamilyId), ficando órfãs e invisíveis no banco.
///  2. Excluir a conta APAGAVA esses órfãos de vez — é o "minhas receitas sumiram" na prática.
///
/// Usado tanto ao ENTRAR numa família (dado solo acompanha a pessoa) quanto ao EXCLUIR a conta
/// (o que era dela fica com a casa).
///
/// Colisão importa: <c>Tag</c> tem índice único por (perfil, escopo, pai, nome) e
/// <c>PurchaseHistory</c> por (perfil, nome). Re-carimbar sem tratar isso estoura o índice — daí
/// a mescla explícita das duas.
/// </summary>
public interface IHouseholdDataMigrationService
{
    Task MigrateAsync(string fromProfileId, string toProfileId, CancellationToken cancellationToken = default);
}

public class HouseholdDataMigrationService : IHouseholdDataMigrationService
{
    private readonly IRepository<Recipe> _recipes;
    private readonly IRepository<PantryItem> _pantry;
    private readonly IRepository<ShoppingItem> _shopping;
    private readonly IRepository<Tag> _tags;
    private readonly IRepository<PurchaseRecord> _purchaseRecords;
    private readonly IRepository<PurchaseHistory> _purchaseHistory;

    public HouseholdDataMigrationService(
        IRepository<Recipe> recipes,
        IRepository<PantryItem> pantry,
        IRepository<ShoppingItem> shopping,
        IRepository<Tag> tags,
        IRepository<PurchaseRecord> purchaseRecords,
        IRepository<PurchaseHistory> purchaseHistory)
    {
        _recipes = recipes;
        _pantry = pantry;
        _shopping = shopping;
        _tags = tags;
        _purchaseRecords = purchaseRecords;
        _purchaseHistory = purchaseHistory;
    }

    public async Task MigrateAsync(string fromProfileId, string toProfileId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(fromProfileId) || string.IsNullOrEmpty(toProfileId) || fromProfileId == toProfileId)
        {
            return;
        }

        var tagIdMap = await MigrateTagsAsync(fromProfileId, toProfileId, cancellationToken);

        foreach (var recipe in await _recipes.FindAsync(r => r.ProfileId == fromProfileId, cancellationToken))
        {
            recipe.ProfileId = toProfileId;
            _recipes.Update(recipe.Id!, recipe);
        }

        foreach (var item in await _pantry.FindAsync(p => p.ProfileId == fromProfileId, cancellationToken))
        {
            item.ProfileId = toProfileId;
            _pantry.Update(item.Id!, item);
        }

        // O item precisa acompanhar o REMAPEAMENTO da tag: se a tag dele foi mesclada numa
        // equivalente da casa destino, o TagId antigo apontaria para uma tag que deixou de existir.
        foreach (var item in await _shopping.FindAsync(s => s.ProfileId == fromProfileId, cancellationToken))
        {
            item.ProfileId = toProfileId;
            if (item.TagId != null && tagIdMap.TryGetValue(item.TagId, out var mappedTagId))
            {
                item.TagId = mappedTagId;
            }
            _shopping.Update(item.Id!, item);
        }

        foreach (var record in await _purchaseRecords.FindAsync(r => r.ProfileId == fromProfileId, cancellationToken))
        {
            record.ProfileId = toProfileId;
            if (record.ScopeTagId != null && tagIdMap.TryGetValue(record.ScopeTagId, out var mappedScopeId))
            {
                record.ScopeTagId = mappedScopeId;
            }
            _purchaseRecords.Update(record.Id!, record);
        }

        await MigratePurchaseHistoryAsync(fromProfileId, toProfileId, cancellationToken);
    }

    /// <summary>
    /// Move as tags resolvendo colisão de nome. Retorna o mapa id-antigo → id-válido-no-destino
    /// (aponta para si mesmo quando a tag só mudou de perfil, ou para a tag equivalente que já
    /// existia lá). Principais antes das subtags: o pai precisa estar remapeado para a subtag
    /// conseguir se localizar — a árvore tem no máximo 2 níveis, então uma passada em cada basta.
    /// </summary>
    private async Task<Dictionary<string, string>> MigrateTagsAsync(
        string fromProfileId, string toProfileId, CancellationToken cancellationToken)
    {
        var map = new Dictionary<string, string>();

        var sourceTags = await _tags.FindAsync(t => t.ProfileId == fromProfileId, cancellationToken);
        if (sourceTags.Count == 0) return map;

        var destTags = await _tags.FindAsync(t => t.ProfileId == toProfileId, cancellationToken);

        static string Key(string scope, string? parentId, string name) =>
            $"{scope}|{parentId ?? string.Empty}|{name.ToLowerInvariant().Trim()}";

        var destByKey = destTags
            .Where(t => t.Id != null)
            .GroupBy(t => Key(t.Scope, t.ParentId, t.Name))
            .ToDictionary(g => g.Key, g => g.First());

        var toDelete = new List<Tag>();

        foreach (var tag in sourceTags.Where(t => t.ParentId == null).OrderBy(t => t.Name))
        {
            MoveOrMerge(tag, null);
        }

        foreach (var tag in sourceTags.Where(t => t.ParentId != null).OrderBy(t => t.Name))
        {
            // Pai já remapeado acima; se o pai sumiu por algum motivo, a subtag vira principal.
            var newParentId = tag.ParentId != null && map.TryGetValue(tag.ParentId, out var mapped)
                ? mapped
                : null;
            MoveOrMerge(tag, newParentId);
        }

        foreach (var tag in toDelete)
        {
            await _tags.DeleteAsync(tag.Id!, cancellationToken);
        }

        return map;

        void MoveOrMerge(Tag tag, string? newParentId)
        {
            var key = Key(tag.Scope, newParentId, tag.Name);
            if (destByKey.TryGetValue(key, out var existing))
            {
                // A casa destino já tem essa tag: os itens passam a apontar para ela.
                map[tag.Id!] = existing.Id!;
                toDelete.Add(tag);
                return;
            }

            tag.ProfileId = toProfileId;
            tag.ParentId = newParentId;
            _tags.Update(tag.Id!, tag);
            map[tag.Id!] = tag.Id!;
            destByKey[key] = tag;
        }
    }

    /// <summary>
    /// Histórico de recompra é único por (perfil, nome): mesma compra nos dois lados vira uma
    /// linha só, somando as contagens e ficando com a data mais recente.
    /// </summary>
    private async Task MigratePurchaseHistoryAsync(
        string fromProfileId, string toProfileId, CancellationToken cancellationToken)
    {
        var source = await _purchaseHistory.FindAsync(h => h.ProfileId == fromProfileId, cancellationToken);
        if (source.Count == 0) return;

        var dest = await _purchaseHistory.FindAsync(h => h.ProfileId == toProfileId, cancellationToken);
        var destByName = dest
            .GroupBy(h => h.Name.ToLowerInvariant().Trim())
            .ToDictionary(g => g.Key, g => g.First());

        foreach (var history in source)
        {
            var name = history.Name.ToLowerInvariant().Trim();
            if (destByName.TryGetValue(name, out var existing))
            {
                existing.TimesBought += history.TimesBought;
                if (history.LastBoughtAt > existing.LastBoughtAt)
                {
                    existing.LastBoughtAt = history.LastBoughtAt;
                }
                _purchaseHistory.Update(existing.Id!, existing);
                await _purchaseHistory.DeleteAsync(history.Id!, cancellationToken);
            }
            else
            {
                history.ProfileId = toProfileId;
                _purchaseHistory.Update(history.Id!, history);
                destByName[name] = history;
            }
        }
    }
}
