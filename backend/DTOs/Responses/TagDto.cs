using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// Tag de 2 níveis com o contador de itens que a UI usa nas faixas de escopo ("Hortifruti 4").
/// </summary>
public class TagDto
{
    public string? Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Nulo = tag principal (a "lista"); preenchido = subtag.</summary>
    public string? ParentId { get; set; }

    public string Scope { get; set; } = "shopping";

    public int UsageFrequency { get; set; }

    /// <summary>
    /// Itens ATIVOS (não marcados) apontando para esta tag. Numa principal soma também os das
    /// subtags — é o número que aparece na faixa de seleção de escopo.
    /// </summary>
    public int ItemCount { get; set; }

    /// <summary>Subtags, já ordenadas. Vazio numa subtag (a árvore tem 2 níveis).</summary>
    public List<TagDto> Children { get; set; } = new();
}
