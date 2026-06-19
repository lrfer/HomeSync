using System.Collections.Generic;
using HomeSync.Api.Models;

namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Solicitação para atualizar os dados ou permissões de um membro da família.
/// </summary>
public class UpdateMemberRequest
{
    /// <summary>
    /// A nova função (Role) do membro da família (ex: Admin, Member).
    /// </summary>
    public string Role { get; set; } = Roles.Member;

    /// <summary>
    /// Lista de abas que este membro tem permissão para visualizar e interagir (ex: recipes, shopping, pantry, diet, dashboard).
    /// </summary>
    public List<string> AllowedTabs { get; set; } = new();
}

