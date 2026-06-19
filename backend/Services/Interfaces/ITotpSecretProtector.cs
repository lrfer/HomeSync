namespace HomeSync.Api.Services;

public interface ITotpSecretProtector
{
    string Protect(string plaintext);
    string Unprotect(string protectedValue);
}
