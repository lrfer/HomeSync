using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Models;

namespace HomeSync.Api.Services;

/// <summary>
/// Resolução e provisionamento das tags em 2 níveis (D2). Concentra as regras que não cabem em
/// índice: profundidade máxima, criação sob demanda e semeadura da "Geral" (D4).
/// </summary>
public interface ITagService
{
    /// <summary>
    /// Devolve a tag "Geral" do perfil no escopo, criando-a se ainda não existir. Perfis criados
    /// depois da migração <c>TagsTwoLevels</c> passam por aqui.
    /// </summary>
    Task<Tag> EnsureDefaultTagAsync(string profileId, string scope = TagScopes.Shopping, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolve um caminho digitado (<c>"mercado/carne"</c>, <c>"hortifruti"</c>) na tag folha
    /// correspondente, criando os níveis que faltarem. Caminho vazio devolve a "Geral".
    /// Mais de 2 níveis é recusado com <see cref="Exceptions.BadRequestException"/> (D2).
    /// </summary>
    Task<Tag> ResolvePathAsync(string? path, string profileId, string scope = TagScopes.Shopping, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lê-ou-cria uma tag pelo par (nome, pai), respeitando a unicidade case-insensitive (D5).
    /// Diferente de <see cref="ResolvePathAsync"/>, trata o nome como literal — um nome que
    /// contenha "/" não é interpretado como caminho.
    /// </summary>
    Task<Tag> GetOrCreateAsync(string name, string? parentId, string profileId, string scope = TagScopes.Shopping, CancellationToken cancellationToken = default);

    /// <summary>
    /// Expande um escopo em todos os TagIds que ele abrange: uma principal cobre a si mesma e as
    /// subtags; uma subtag cobre só a si mesma. Base do "finish escopado" da Fase 2.
    /// </summary>
    Task<List<string>> ExpandScopeAsync(string tagId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Valida que <paramref name="parentId"/> existe, pertence ao perfil/escopo e é uma tag
    /// principal — a garantia de que a árvore nunca passa de 2 níveis.
    /// </summary>
    Task EnsureValidParentAsync(string parentId, string profileId, string scope, CancellationToken cancellationToken = default);
}
