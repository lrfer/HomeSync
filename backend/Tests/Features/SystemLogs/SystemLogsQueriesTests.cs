using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Features.SystemLogs;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Repositories.Interfaces;
using Moq;
using Xunit;

namespace HomeSync.Api.Tests.Features.SystemLogs;

public class SystemLogsQueriesTests
{
    private readonly Mock<IRepository<SystemLog>> _logsRepositoryMock = new();
    private readonly GetSystemLogsQueryHandler _handler;

    public SystemLogsQueriesTests()
    {
        _handler = new GetSystemLogsQueryHandler(_logsRepositoryMock.Object);
    }

    [Fact]
    public async Task HandleAsync_PageSizeGigante_DeveSofrerClampPara1000()
    {
        var query = new GetSystemLogsQuery(null, null, null, null, null, 1, 999999);
        
        _logsRepositoryMock.Setup(r => r.CountAsync(It.IsAny<ISpecification<SystemLog>>(), It.IsAny<CancellationToken>()))
                           .ReturnsAsync(5000);
                           
        var logsRetornados = new List<SystemLog>();
        _logsRepositoryMock.Setup(r => r.FindAsync(It.IsAny<ISpecification<SystemLog>>(), It.IsAny<CancellationToken>()))
                           .Callback<ISpecification<SystemLog>, CancellationToken>((spec, _) => 
                           {
                               // Verifica se o specification recebeu o take com clamp
                               spec.Take.Should().Be(1000);
                           })
                           .ReturnsAsync(logsRetornados);

        var result = await _handler.HandleAsync(query);

        // Se total é 5000 e clamp é 1000, devem ser 5 páginas
        result.TotalPages.Should().Be(5);
    }

    [Fact]
    public async Task HandleAsync_PageSizeZero_DeveSofrerClampPara1()
    {
        var query = new GetSystemLogsQuery(null, null, null, null, null, 1, 0);
        
        _logsRepositoryMock.Setup(r => r.CountAsync(It.IsAny<ISpecification<SystemLog>>(), It.IsAny<CancellationToken>()))
                           .ReturnsAsync(10);
                           
        var logsRetornados = new List<SystemLog>();
        _logsRepositoryMock.Setup(r => r.FindAsync(It.IsAny<ISpecification<SystemLog>>(), It.IsAny<CancellationToken>()))
                           .Callback<ISpecification<SystemLog>, CancellationToken>((spec, _) => 
                           {
                               spec.Take.Should().Be(1);
                           })
                           .ReturnsAsync(logsRetornados);

        var result = await _handler.HandleAsync(query);

        result.TotalPages.Should().Be(10); // 10 / 1
    }

    [Fact]
    public async Task HandleAsync_PageNegativa_DeveMudarPara1()
    {
        var query = new GetSystemLogsQuery(null, null, null, null, null, -5, 50);
        
        _logsRepositoryMock.Setup(r => r.CountAsync(It.IsAny<ISpecification<SystemLog>>(), It.IsAny<CancellationToken>()))
                           .ReturnsAsync(100);
                           
        var logsRetornados = new List<SystemLog>();
        _logsRepositoryMock.Setup(r => r.FindAsync(It.IsAny<ISpecification<SystemLog>>(), It.IsAny<CancellationToken>()))
                           .Callback<ISpecification<SystemLog>, CancellationToken>((spec, _) => 
                           {
                               spec.Skip.Should().Be(0); // (Page 1 - 1) * 50 = 0
                           })
                           .ReturnsAsync(logsRetornados);

        await _handler.HandleAsync(query);
    }
}
