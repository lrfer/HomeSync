using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Features.Auth.Commands;

public record ForgotPasswordCommand(string Email) : ICommand;

public class ForgotPasswordCommandHandler : ICommandHandler<ForgotPasswordCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<PasswordResetToken> _resetTokenRepository;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ForgotPasswordCommandHandler> _logger;

    public ForgotPasswordCommandHandler(
        IRepository<User> userRepository,
        IRepository<PasswordResetToken> resetTokenRepository,
        IEmailService emailService,
        IConfiguration configuration,
        ILogger<ForgotPasswordCommandHandler> logger)
    {
        _userRepository = userRepository;
        _resetTokenRepository = resetTokenRepository;
        _emailService = emailService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task HandleAsync(ForgotPasswordCommand command, CancellationToken cancellationToken = default)
    {
        var cleanEmail = command.Email.ToLowerInvariant().Trim();
        var user = await _userRepository.FindOneAsync(u => u.Email.ToLower() == cleanEmail);

        // Silencioso quando o e-mail não existe — evita enumeração
        if (user == null) return;

        // Invalidar tokens anteriores pendentes do mesmo usuário
        var existing = await _resetTokenRepository.FindAsync(t => t.UserId == user.Id && !t.Used);
        foreach (var old in existing)
        {
            old.Used = true;
            await _resetTokenRepository.UpdateAsync(old.Id!, old);
        }

        // Gerar token opaco (32 bytes = 256 bits de entropia)
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');

        var tokenHash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rawToken)));

        await _resetTokenRepository.CreateAsync(new PasswordResetToken
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id!,
            TokenHash = tokenHash,
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            Used = false,
            CreatedAt = DateTime.UtcNow
        });

        var frontendBase = _configuration["Email:FrontendBaseUrl"]?.TrimEnd('/') ?? "http://localhost:5173";
        var resetLink = $"{frontendBase}/reset-password?token={Uri.EscapeDataString(rawToken)}";

        try
        {
            await _emailService.SendPasswordResetEmailAsync(user.Email, user.Name, resetLink);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao enviar e-mail de redefinição para {Email}", cleanEmail);
        }
    }
}
