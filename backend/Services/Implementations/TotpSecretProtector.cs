using Microsoft.AspNetCore.DataProtection;

namespace HomeSync.Api.Services.Implementations;

public class TotpSecretProtector : ITotpSecretProtector
{
    private readonly IDataProtector _protector;

    public TotpSecretProtector(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("HomeSync.TwoFactorSecret.v1");
    }

    public string Protect(string plaintext) => _protector.Protect(plaintext);

    public string Unprotect(string protectedValue) => _protector.Unprotect(protectedValue);
}
