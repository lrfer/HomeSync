using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace HomeSync.Api.Services.Implementations;

public class SmtpEmailService : IEmailService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(IConfiguration configuration, ILogger<SmtpEmailService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendPasswordResetEmailAsync(string toEmail, string toName, string resetLink)
    {
        var smtpHost = _configuration["Email:SmtpHost"];

        // Em desenvolvimento sem SMTP configurado, apenas loga o link
        if (string.IsNullOrEmpty(smtpHost))
        {
            _logger.LogWarning(
                "[DEV] Link de redefinição de senha para {Email}: {Link}",
                toEmail, resetLink);
            return;
        }

        var from = _configuration["Email:From"] ?? "noreply@homesync.com";
        var fromName = _configuration["Email:FromName"] ?? "HomeSync";
        var port = int.TryParse(_configuration["Email:SmtpPort"], out var p) ? p : 587;
        var useSsl = !string.Equals(_configuration["Email:UseSsl"], "false", StringComparison.OrdinalIgnoreCase);
        var username = _configuration["Email:Username"];
        var password = _configuration["Email:Password"];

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
                    <a href="{resetLink}"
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

        using var client = new SmtpClient();
        var socketOptions = useSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None;
        await client.ConnectAsync(smtpHost, port, socketOptions);

        if (!string.IsNullOrEmpty(username))
            await client.AuthenticateAsync(username, password ?? string.Empty);

        await client.SendAsync(message);
        await client.DisconnectAsync(true);

        _logger.LogInformation("E-mail de redefinição de senha enviado para {Email}", toEmail);
    }
}
