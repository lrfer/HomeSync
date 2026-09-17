using System;

namespace HomeSync.Api.Models;

/// <summary>
/// Escopos possíveis de uma tag. A tag é sempre local a um escopo — "Carne" de compras não é a
/// mesma entidade que "Carne" de receitas.
/// </summary>
public static class TagScopes
{
    public const string Shopping = "shopping";
    public const string Recipe = "recipe";
    public const string Pantry = "pantry";

    public static readonly string[] All = { Shopping, Recipe, Pantry };

    public static bool IsValid(string? scope) => scope is not null && Array.IndexOf(All, scope) >= 0;
}

/// <summary>
/// Tag hierárquica de NO MÁXIMO 2 níveis (D2): principal (<see cref="ParentId"/> nulo) → subtag.
/// Em compras a tag principal É a lista (D1) — substitui o antigo <c>ShoppingItem.ListName</c>,
/// que vivia no <c>localStorage</c> e por isso não era compartilhado entre os membros da família.
/// </summary>
public class Tag : IEntity
{
    /// <summary>Nome da tag semeada por perfil; item sem tag cai nela (D4).</summary>
    public const string DefaultName = "Geral";

    public string? Id { get; set; }

    public uint Version { get; set; }

    /// <summary>
    /// Único por (perfil, escopo, pai) — case-insensitive via <c>citext</c> (D5). "Mercado→Carne"
    /// e "Açougue→Carne" coexistem porque o pai faz parte da chave.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Nulo = tag principal. Preenchido = subtag. O handler garante que o pai apontado seja
    /// principal (não dá para expressar "profundidade máxima 2" num índice).
    /// </summary>
    public string? ParentId { get; set; }

    /// <summary>Fronteira de INQUILINATO: a casa a que esta tag pertence. Ver Recipe.ProfileId.</summary>
    public string? ProfileId { get; set; }

    /// <summary>AUTORIA: quem criou. Vira null na exclusão de conta; a tag fica com a família.</summary>
    public string? CreatedByUserId { get; set; }

    /// <summary>Um de <see cref="TagScopes"/>.</summary>
    public string Scope { get; set; } = TagScopes.Shopping;

    /// <summary>Quantas vezes a tag foi usada — ordena o seletor de escopo pelas mais frequentes.</summary>
    public int UsageFrequency { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
