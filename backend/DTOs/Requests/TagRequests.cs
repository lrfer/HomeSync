namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Criação de tag. Sem <see cref="ParentId"/>, o <see cref="Name"/> aceita o caminho inline
/// ("mercado/carne") e os níveis que faltarem são criados.
/// </summary>
public class CreateTagRequest
{
    public string Name { get; set; } = string.Empty;
    public string? ParentId { get; set; }
    public string Scope { get; set; } = "shopping";
}

public class RenameTagRequest
{
    public string Name { get; set; } = string.Empty;
}
