namespace HomeSync.Api.Models;

public class User : IEntity
{
    public string? Id { get; set; }

    public uint Version { get; set; }


    public string Email { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? PictureUrl { get; set; }
    public string? FamilyId { get; set; }
    public string? PasswordHash { get; set; }
    
    /// <summary>
    /// Roles: "SystemAdmin" | "FamilyAdmin" | "Member"
    /// </summary>
    public string Role { get; set; } = Roles.Member;

    /// <summary>
    /// Permissões de telas/abas visíveis.
    /// Ex: ["recipes", "shopping", "pantry", "diet", "dashboard"]
    /// </summary>
    public List<string> AllowedTabs { get; set; } = new() { "recipes", "shopping", "pantry", "diet", "dashboard" };

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Segredo TOTP em Base32. Presente apenas para SystemAdmin com 2FA ativado.
    /// </summary>
    public string? TwoFactorSecret { get; set; }

    /// <summary>
    /// Id estável da conta Google (claim <c>sub</c>) vinculada. É por ele — não pelo e-mail — que o
    /// login com Google reencontra o usuário: o e-mail de uma conta Google pode mudar, o <c>sub</c> não.
    /// </summary>
    public string? GoogleSubject { get; set; }

    public void UpdatePrivileges(string role, List<string> allowedTabs)
    {
        if (!Roles.IsValid(role))
        {
            throw new ArgumentException("error.invalidRole");
        }
        Role = role;
        AllowedTabs = allowedTabs ?? new List<string>();
        if (role == Roles.SystemAdmin && !AllowedTabs.Contains("remove_member"))
        {
            AllowedTabs.Add("remove_member");
        }
    }
}
