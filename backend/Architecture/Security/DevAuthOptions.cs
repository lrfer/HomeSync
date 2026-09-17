using Microsoft.Extensions.Hosting;

namespace HomeSync.Api.Architecture.Security;

/// <summary>
/// Atalhos de desenvolvimento que ENFRAQUECEM a autenticação. Cada um é uma decisão de segurança
/// separada e precisa ser ligada explicitamente — antes todos vinham juntos de
/// <c>IHostEnvironment.IsDevelopment()</c>, então um único <c>ASPNETCORE_ENVIRONMENT=Development</c>
/// (o default do docker-compose base) abria identidade falsa por header, seed anônimo e perfil
/// ativo arbitrário de uma vez. Com o backend exposto por túnel (ngrok) para testar no celular,
/// isso virava bypass de auth acessível pela internet.
///
/// O default de TODOS é <c>false</c>, inclusive em Development: quem quer o atalho liga um por um
/// e sabe o que ligou. <see cref="ThrowIfEnabledOutsideDevelopment"/> impede que qualquer um deles
/// suba fora de Development, mesmo que a configuração diga o contrário.
/// </summary>
public class DevAuthOptions
{
    public const string SectionName = "DevAuth";

    /// <summary>
    /// Aceita <c>X-User-Id</c> / <c>X-Family-Id</c> / <c>X-User-Role</c> e as query strings
    /// <c>?userId=</c> / <c>?requestingUserId=</c> como identidade quando não há JWT.
    /// </summary>
    public bool AllowHeaderIdentity { get; set; }

    /// <summary>Libera <c>POST /api/v1/seed</c> sem autenticação.</summary>
    public bool AllowAnonymousSeed { get; set; }

    /// <summary>
    /// Honra qualquer <c>X-Active-Profile-Id</c> enviado pelo cliente, sem checar se o perfil
    /// pertence ao usuário autenticado.
    /// </summary>
    public bool AllowArbitraryActiveProfile { get; set; }

    public bool AnyEnabled => AllowHeaderIdentity || AllowAnonymousSeed || AllowArbitraryActiveProfile;

    /// <summary>
    /// Falha na inicialização se algum atalho estiver ligado fora de Development. É a rede de
    /// segurança para um <c>.env</c> de produção que herdou uma flag de dev por descuido: o app
    /// não sobe em vez de subir inseguro em silêncio.
    /// </summary>
    public void ThrowIfEnabledOutsideDevelopment(IHostEnvironment environment)
    {
        if (!AnyEnabled || environment.IsDevelopment())
        {
            return;
        }

        var enabled = new List<string>();
        if (AllowHeaderIdentity) enabled.Add($"{SectionName}:{nameof(AllowHeaderIdentity)}");
        if (AllowAnonymousSeed) enabled.Add($"{SectionName}:{nameof(AllowAnonymousSeed)}");
        if (AllowArbitraryActiveProfile) enabled.Add($"{SectionName}:{nameof(AllowArbitraryActiveProfile)}");

        throw new InvalidOperationException(
            $"Atalho(s) de desenvolvimento habilitado(s) em ambiente '{environment.EnvironmentName}': " +
            $"{string.Join(", ", enabled)}. Estes bypasses só podem existir em Development.");
    }
}
