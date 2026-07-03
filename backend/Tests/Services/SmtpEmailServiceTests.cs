using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Services.Implementations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Hosting;
using Moq;
using Xunit;

namespace HomeSync.Api.Tests.Services;

public class SmtpEmailServiceTests
{
    private static IOptions<SmtpEmailService.SmtpSettings> Config(params (string Key, string Value)[] pairs)
    {
        var settings = new SmtpEmailService.SmtpSettings();
        foreach(var pair in pairs)
        {
            if (pair.Key == "Email:SmtpHost") settings.SmtpHost = pair.Value;
        }
        return Options.Create(settings);
    }

    // Sem Email:SmtpHost (cenário dev), o serviço deve apenas logar o link e retornar —
    // NUNCA tentar conectar num SMTP inexistente (o que lançaria e vazaria erro ao chamador).
    [Fact]
    public async Task SendPasswordResetEmail_SemSmtpHost_LogaERetornaSemLancar()
    {
        var loggerMock = new Mock<ILogger<SmtpEmailService>>();
        var envMock = new Mock<IWebHostEnvironment>();
        var optionsMock = Config();
        var sut = new SmtpEmailService(optionsMock, loggerMock.Object, envMock.Object);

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
