namespace HomeSync.Api.Models;

public static class Roles
{
    public const string SystemAdmin = "SystemAdmin";
    public const string FamilyAdmin = "FamilyAdmin";
    public const string Member = "Member";
}

public static class AllowedTabs
{
    public const string Recipes = "recipes";
    public const string Shopping = "shopping";
    public const string Pantry = "pantry";
    public const string Diet = "diet";
    public const string Dashboard = "dashboard";
    public const string RemoveMember = "remove_member";
}

public static class CacheKeys
{
    public static string GetUserPermissionsKey(string userId) => $"UserPerms_{userId}";
}
