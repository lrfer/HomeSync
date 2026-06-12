namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// DTO representando um perfil de usuário individual (dentro de uma conta familiar).
/// </summary>
public class UserProfileDto
{
    /// <summary>
    /// ID exclusivo do perfil de usuário.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Nome do perfil.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// URL para o avatar ou ícone do perfil (opcional).
    /// </summary>
    public string? AvatarUrl { get; set; }

    /// <summary>
    /// PIN de acesso para o modo de visualização somente leitura (opcional).
    /// </summary>
    public string? ReadOnlyPin { get; set; }
}

