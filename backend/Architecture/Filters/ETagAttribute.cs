using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HomeSync.Api.Architecture.Filters;

public class ETagAttribute : ActionFilterAttribute
{
    public override void OnActionExecuted(ActionExecutedContext context)
    {
        var request = context.HttpContext.Request;

        if (request.Method == HttpMethod.Get.Method && context.Result is ObjectResult objResult)
        {
            var content = JsonSerializer.Serialize(objResult.Value);
            var etag = GenerateETag(content);

            if (request.Headers.Keys.Contains("If-None-Match"))
            {
                var clientETag = request.Headers["If-None-Match"].ToString();
                if (clientETag == etag)
                {
                    context.Result = new StatusCodeResult(304);
                    return;
                }
            }

            context.HttpContext.Response.Headers["ETag"] = etag;
            // Respostas de API são específicas do usuário (dependem do JWT): 'private' impede
            // caches compartilhados (proxy/CDN) de guardá-las; 'no-cache' obriga revalidação
            // com If-None-Match (que é o propósito do ETag).
            context.HttpContext.Response.Headers["Cache-Control"] = "private, no-cache";
        }

        base.OnActionExecuted(context);
    }

    /// <summary>
    /// R22-B8: era MD5. Não há risco de segurança aqui (é só cache-busting, não assinatura), mas
    /// MD5 é bloqueado sob política FIPS — o processo lança em vez de degradar — e acende alerta
    /// em scanner à toa. SHA-256 truncado em 16 bytes dá o mesmo tamanho de ETag sem nada disso.
    /// </summary>
    private static string GenerateETag(string content)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(content));
        return $"\"{Convert.ToHexString(hash, 0, 16).ToLowerInvariant()}\"";
    }
}
