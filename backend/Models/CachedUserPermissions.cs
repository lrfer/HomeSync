using System.Collections.Generic;

namespace HomeSync.Api.Models;

public record CachedUserPermissions(string Role, List<string> AllowedTabs, string? FamilyId);
