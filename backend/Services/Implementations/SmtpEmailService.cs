using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using System.Web;
using Polly;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace HomeSync.Api.Services.Implementations;

public class SmtpEmailService : IEmailService
{
    public class SmtpSettings
    {
        public string? SmtpHost { get; set; }
        public string? From { get; set; }
        public string? FromName { get; set; }
        public int SmtpPort { get; set; } = 587;
        public bool UseSsl { get; set; } = true;
        public string? Username { get; set; }
        public string? Password { get; set; }
    }

    private readonly SmtpSettings _settings;
    private readonly ILogger<SmtpEmailService> _logger;
    private readonly IWebHostEnvironment _env;

    public SmtpEmailService(IOptions<SmtpSettings> options, ILogger<SmtpEmailService> logger, IWebHostEnvironment env)
    {
        _settings = options.Value;
        _logger = logger;
        _env = env;
    }

    public async Task SendPasswordResetEmailAsync(string toEmail, string toName, string resetLink, CancellationToken cancellationToken = default)
    {
        var smtpHost = _settings.SmtpHost;

        // Em desenvolvimento sem SMTP configurado, apenas loga o link
        if (string.IsNullOrEmpty(smtpHost))
        {
            if (_env.IsDevelopment())
            {
                _logger.LogWarning(
                    "[DEV] Link de redefinição de senha para {Email}: {Link}",
                    toEmail, resetLink);
            }
            else
            {
                _logger.LogWarning("SMTP não está configurado. E-mail não enviado para {Email}.", toEmail);
            }
            return;
        }

        var from = _settings.From ?? "noreply@homesync.com";
        var fromName = _settings.FromName ?? "HomeSync";
        var port = _settings.SmtpPort;
        var useSsl = _settings.UseSsl;
        var username = _settings.Username;
        var password = _settings.Password;
        
        var safeResetLink = HttpUtility.HtmlEncode(resetLink);

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(fromName, from));
        message.To.Add(new MailboxAddress(toName, toEmail));
        message.Subject = "Redefinição de senha — HomeSync";
        message.Body = new BodyBuilder
        {
            HtmlBody = $"""
                <div style="font-family:sans-serif;max-width:480px;margin:0 auto">
                  <h2 style="color:#1e40af">Redefinir sua senha</h2>
                  <p>Recebemos uma solicitação para redefinir a senha da sua conta HomeSync.</p>
                  <p style="margin:24px 0">
                    <a href="{safeResetLink}"
                       style="background:#2563eb;color:white;padding:12px 28px;border-radius:6px;text-decoration:none;font-weight:600">
                      Redefinir senha
                    </a>
                  </p>
                  <p style="color:#6b7280;font-size:14px">
                    Este link expira em <strong>1 hora</strong>.<br>
                    Se você não solicitou a redefinição, ignore este e-mail — sua senha permanece inalterada.
                  </p>
                </div>
                """,
            TextBody = $"Para redefinir sua senha no HomeSync acesse: {resetLink}\n\nEste link expira em 1 hora. Se você não solicitou a redefinição, ignore este e-mail."
        }.ToMessageBody();

        var socketOptions = useSsl ? SecureSocketOptions.Auto : SecureSocketOptions.None;

        var retryPolicy = Policy
            .Handle<SmtpCommandException>()
            .Or<System.IO.IOException>()
            .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                (exception, timeSpan, retryCount, context) =>
                {
                    _logger.LogWarning(exception, "Tentativa {RetryCount} de envio de e-mail falhou. Tentando novamente em {TimeSpan}s.", retryCount, timeSpan.TotalSeconds);
                });

        await retryPolicy.ExecuteAsync(async () =>
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(smtpHost, port, socketOptions, cancellationToken);

            if (!string.IsNullOrEmpty(username))
                await client.AuthenticateAsync(username, password ?? string.Empty, cancellationToken);

            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
        });

        _logger.LogInformation("E-mail de redefinição de senha enviado para {Email}", toEmail);
    }
}
