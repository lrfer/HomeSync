using System.Collections.Generic;
using HomeSync.Api.Models;

namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// DTO representando dados resumidos de um usuário.
/// </summary>
public class UserDto
{
    /// <summary>
    /// ID exclusivo do usuário.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// E-mail do usuário.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Nome completo ou de exibição do usuário.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// URL da foto de perfil do usuário (opcional).
    /// </summary>
    public string? PictureUrl { get; set; }

    /// <summary>
    /// ID do grupo familiar associado (se houver).
    /// </summary>
    public string? FamilyId { get; set; }

    /// <summary>
    /// Função de permissão do usuário (ex: SystemAdmin, FamilyAdmin, Member).
    /// </summary>
    public string Role { get; set; } = Roles.Member;

    /// <summary>
    /// Abas às quais o usuário tem permissão de acesso.
    /// </summary>
    public List<string> AllowedTabs { get; set; } = new();
}

