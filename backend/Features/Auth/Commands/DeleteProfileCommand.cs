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

public record DeleteProfileCommand(string Id) : ICommand;

public class DeleteProfileCommandHandler : ICommandHandler<DeleteProfileCommand>
{
    private readonly IRepository<UserProfile> _profileRepository;

    public DeleteProfileCommandHandler(IRepository<UserProfile> profileRepository)
    {
        _profileRepository = profileRepository;
    }

    public async Task HandleAsync(DeleteProfileCommand command, CancellationToken cancellationToken = default)
    {
        await _profileRepository.DeleteAsync(command.Id);
    }
}
