namespace HomeSync.Api.Models;

public static class Roles
{
    public const string SystemAdmin = "SystemAdmin";
    public const string FamilyAdmin = "FamilyAdmin";
    public const string Member = "Member";

    public static readonly string[] All = { SystemAdmin, FamilyAdmin, Member };

    public static bool IsValid(string? role) => role is not null && Array.IndexOf(All, role) >= 0;
}

public static class AllowedTabs
{
    public const string Recipes = "recipes";
    public const string Shopping = "shopping";
    public const string Pantry = "pantry";
    public const string Diet = "diet";
    public const string Dashboard = "dashboard";
    public const string RemoveMember = "remove_member";

    public static readonly string[] All = { Recipes, Shopping, Pantry, Diet, Dashboard, RemoveMember };

    public static bool IsValid(string? tab) => tab is not null && Array.IndexOf(All, tab) >= 0;
}

public static class ApiLimits
{
    /// <summary>
    /// Teto do upload de OCR. R22-S12: só o endpoint de cupom fiscal tinha limite; despensa e
    /// dieta liam o arquivo inteiro num MemoryStream ANTES de validar a assinatura e mandavam
    /// ao Gemini. Vale para os três.
    /// </summary>
    public const long MaxOcrFileSize = 10_000_000; // 10 MB
}

public static class CacheKeys
{
    public static string GetUserPermissionsKey(string userId) => $"UserPerms_{userId}";
    public static string GetProfileOwnerKey(string profileId) => $"profile_owner_{profileId}";
    public static string GetTotpPendingKey(string pendingToken) => $"totp_pending:{pendingToken}";
    public static string GetTotpSetupKey(string userId) => $"totp_setup:{userId}";
    public static string GetLoginAttemptsKey(string email) => $"login_attempts:{email}";
    public static string GetTotpAttemptsKey(string pendingToken) => $"totp_attempts:{pendingToken}";
    public static string GetTotpLastStepKey(string userId) => $"totp_last_step:{userId}";

    // Lock distribuído de migração (usado pelo ConnectionMultiplexer direto, fora do InstanceName "HomeSync_").
    public const string MigrationLock = "homesync_migration_lock";
}
