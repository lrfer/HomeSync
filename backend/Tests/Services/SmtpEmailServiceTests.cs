using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Services.Implementations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace HomeSync.Api.Tests.Services;

public class SmtpEmailServiceTests
{
    private static IConfiguration Config(params (string Key, string Value)[] pairs)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(pairs.ToDictionary(p => p.Key, p => (string?)p.Value))
            .Build();

    // Sem Email:SmtpHost (cenário dev), o serviço deve apenas logar o link e retornar —
    // NUNCA tentar conectar num SMTP inexistente (o que lançaria e vazaria erro ao chamador).
    [Fact]
    public async Task SendPasswordResetEmail_SemSmtpHost_LogaERetornaSemLancar()
    {
        var loggerMock = new Mock<ILogger<SmtpEmailService>>();
        var sut = new SmtpEmailService(Config(), loggerMock.Object);

        var act = async () => await sut.SendPasswordResetEmailAsync("user@x.com", "User", "https://app/reset?token=abc");

        await act.Should().NotThrowAsync();
        loggerMock.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
