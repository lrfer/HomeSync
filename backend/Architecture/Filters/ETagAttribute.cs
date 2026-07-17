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

    private static string GenerateETag(string content)
    {
        using var md5 = MD5.Create();
        var hash = md5.ComputeHash(Encoding.UTF8.GetBytes(content));
        var hex = BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        return $"\"{hex}\"";
    }
}
