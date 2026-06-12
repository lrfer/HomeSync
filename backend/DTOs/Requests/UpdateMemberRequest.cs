using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Requests;

public class UpdateMemberRequest
{
    public string Role { get; set; } = "Member";
    public List<string> AllowedTabs { get; set; } = new();
}
