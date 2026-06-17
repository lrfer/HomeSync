using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Authorization;

public class TabRequirement : IAuthorizationRequirement
{
    public string Tab { get; }
    public TabRequirement(string tab) => Tab = tab;
}
