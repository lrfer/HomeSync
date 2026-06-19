using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Configuration;

namespace HomeSync.Api.Architecture.Security;

public interface ISuperAdminPolicy
{
    bool IsSuperAdmin(string email);
}

public class SuperAdminPolicy : ISuperAdminPolicy
{
    private readonly IConfiguration _configuration;

    public SuperAdminPolicy(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public bool IsSuperAdmin(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;

        var cleanEmail = email.ToLowerInvariant().Trim();
        var superAdminEmails = _configuration.GetSection("SuperAdminEmails").Get<List<string>>()
            ?? new List<string> { "admin@homesync.com" };
            
        return superAdminEmails.Contains(cleanEmail, StringComparer.OrdinalIgnoreCase);
    }
}
