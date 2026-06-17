namespace HomeSync.Api.Models;

public class User : IEntity
{
    public string? Id { get; set; }

    public int Version { get; set; }


    public string Email { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? PictureUrl { get; set; }
    public string? FamilyId { get; set; }
    public string? PasswordHash { get; set; }
    
    /// <summary>
    /// Roles: "SystemAdmin" | "FamilyAdmin" | "Member"
    /// </summary>
    public string Role { get; set; } = "Member";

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

    public void UpdatePrivileges(string role, List<string> allowedTabs)
    {
        if (role != "SystemAdmin" && role != "FamilyAdmin" && role != "Member")
        {
            throw new ArgumentException("Cargo/Role inválido.");
        }
        Role = role;
        AllowedTabs = allowedTabs ?? new List<string>();
        if (role == "SystemAdmin" && !AllowedTabs.Contains("remove_member"))
        {
            AllowedTabs.Add("remove_member");
        }
    }
}
