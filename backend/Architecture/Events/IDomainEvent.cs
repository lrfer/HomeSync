using System;

namespace HomeSync.Api.Architecture.Events;

/// <summary>
/// Interface marcadora para eventos de domínio.
/// </summary>
public interface IDomainEvent
{
    DateTime OccurredOn { get; }
}
