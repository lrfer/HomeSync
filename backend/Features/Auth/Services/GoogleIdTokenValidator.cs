using System;
using System.Linq;
using System.Threading.Tasks;
using Google.Apis.Auth;
using Microsoft.Extensions.Options;

namespace HomeSync.Api.Features.Auth.Services;

/// <summary>
/// Configuração do login com Google (seção <c>GoogleAuth</c>). Separada de <c>Google:ApiKey</c>,
/// que é a chave do Gemini (OCR de nota) — coisas diferentes, credenciais diferentes.
/// </summary>
public class GoogleAuthOptions
{
    public const string SectionName = "GoogleAuth";

    /// <summary>
    /// OAuth client IDs do HomeSync — na prática o do tipo Web: o login nativo do Android também
    /// emite o token com ele como audiência. Um ID token só é aceito se foi emitido PARA
    /// um deles (claim <c>aud</c>) — sem isso, token de qualquer outro app que use "Entrar com
    /// Google" serviria para logar aqui. Vazio = login com Google desligado.
    /// </summary>
    public string[] ClientIds { get; set; } = Array.Empty<string>();

    public bool Enabled => ClientIds.Any(id => !string.IsNullOrWhiteSpace(id));
}

/// <summary>Identidade extraída de um ID token do Google já validado.</summary>
public record GoogleIdentity(string Subject, string Email, bool EmailVerified, string? Name, string? PictureUrl);

public interface IGoogleIdTokenValidator
{
    bool IsEnabled { get; }

    /// <summary>Valida assinatura, emissor, expiração e audiência. Token inválido → null.</summary>
    Task<GoogleIdentity?> ValidateAsync(string idToken);
}

public class GoogleIdTokenValidator : IGoogleIdTokenValidator
{
    private readonly GoogleAuthOptions _options;

    public GoogleIdTokenValidator(IOptions<GoogleAuthOptions> options)
    {
        _options = options.Value;
    }

    public bool IsEnabled => _options.Enabled;

    public async Task<GoogleIdentity?> ValidateAsync(string idToken)
    {
        if (!IsEnabled || string.IsNullOrWhiteSpace(idToken)) return null;

        try
        {
            // A biblioteca baixa (e cacheia) as chaves públicas do Google e confere assinatura,
            // emissor (accounts.google.com), expiração e audiência.
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = _options.ClientIds.Where(id => !string.IsNullOrWhiteSpace(id)).ToArray(),
            });

            if (string.IsNullOrEmpty(payload.Subject) || string.IsNullOrEmpty(payload.Email)) return null;

            return new GoogleIdentity(payload.Subject, payload.Email, payload.EmailVerified, payload.Name, payload.Picture);
        }
        catch (InvalidJwtException)
        {
            return null;
        }
    }
}
