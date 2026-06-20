using System;
using System.Collections.Generic;

namespace HomeSync.Api.Features.SystemLogs;

public static class SystemLogsHelpers
{
    public static readonly string[] KeysToMask = new[] 
    { 
        "PasswordHash", "TwoFactorSecret", "password_hash", "two_factor_secret", "RefreshToken", "refresh_token" 
    };

    public static string? TryGetStringValue(Dictionary<string, object?> dict, params string[] candidateKeys)
    {
        foreach (var k in candidateKeys)
        {
            if (dict.TryGetValue(k, out var val) && val != null)
            {
                return val.ToString();
            }
        }
        return null;
    }

    public static void MaskSensitiveFields(Dictionary<string, object?> row)
    {
        foreach (var key in KeysToMask)
        {
            if (row.ContainsKey(key) && row[key] != null)
            {
                row[key] = "[PROTEGIDO]";
            }
        }
    }
}
