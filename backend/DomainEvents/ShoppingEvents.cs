using System;
using System.Collections.Generic;
using HomeSync.Api.Architecture.Events;

namespace HomeSync.Api.DomainEvents;

public class ShoppingItemCreatedEvent : IDomainEvent
{
    public string ItemName { get; }
    public double Quantity { get; }
    public string Unit { get; }
    public string? ProfileId { get; }
    public string? UserId { get; }
    public string UserName { get; }
    public DateTime OccurredOn { get; init; }

    public ShoppingItemCreatedEvent(string itemName, double quantity, string unit, string? profileId, string? userId, string userName)
    {
        ItemName = itemName;
        Quantity = quantity;
        Unit = unit;
        ProfileId = profileId;
        UserId = userId;
        UserName = userName;
        OccurredOn = DateTime.UtcNow;
    }
}

public class ShoppingItemCheckedEvent : IDomainEvent
{
    public string ItemName { get; }
    public bool IsChecked { get; }
    public string? ActiveProfileId { get; }
    public string? ProfileId { get; }
    public string? UserId { get; }
    public string UserName { get; }
    public DateTime OccurredOn { get; init; }

    public ShoppingItemCheckedEvent(string itemName, bool isChecked, string? activeProfileId, string? profileId, string? userId, string userName)
    {
        ItemName = itemName;
        IsChecked = isChecked;
        ActiveProfileId = activeProfileId;
        ProfileId = profileId;
        UserId = userId;
        UserName = userName;
        OccurredOn = DateTime.UtcNow;
    }
}

public class ShoppingItemEditedEvent : IDomainEvent
{
    public string ItemName { get; }
    public string? ProfileId { get; }
    public string? UserId { get; }
    public string UserName { get; }
    public DateTime OccurredOn { get; init; }

    public ShoppingItemEditedEvent(string itemName, string? profileId, string? userId, string userName)
    {
        ItemName = itemName;
        ProfileId = profileId;
        UserId = userId;
        UserName = userName;
        OccurredOn = DateTime.UtcNow;
    }
}

public class ShoppingItemDeletedEvent : IDomainEvent
{
    public string ItemName { get; }
    public string? ProfileId { get; }
    public string? UserId { get; }
    public string UserName { get; }
    public DateTime OccurredOn { get; init; }

    public ShoppingItemDeletedEvent(string itemName, string? profileId, string? userId, string userName)
    {
        ItemName = itemName;
        ProfileId = profileId;
        UserId = userId;
        UserName = userName;
        OccurredOn = DateTime.UtcNow;
    }
}

public class ShoppingItemsClearedEvent : IDomainEvent
{
    public string? ProfileId { get; }
    public string? UserId { get; }
    public string UserName { get; }
    public DateTime OccurredOn { get; init; }

    public ShoppingItemsClearedEvent(string? profileId, string? userId, string userName)
    {
        ProfileId = profileId;
        UserId = userId;
        UserName = userName;
        OccurredOn = DateTime.UtcNow;
    }
}

public class ShoppingItemsBatchImportedEvent : IDomainEvent
{
    public int Count { get; }
    public string? ProfileId { get; }
    public string? UserId { get; }
    public string UserName { get; }
    public DateTime OccurredOn { get; init; }

    public ShoppingItemsBatchImportedEvent(int count, string? profileId, string? userId, string userName)
    {
        Count = count;
        ProfileId = profileId;
        UserId = userId;
        UserName = userName;
        OccurredOn = DateTime.UtcNow;
    }
}

/// <summary>
/// Itens que de fato foram COMPRADOS (finalização da lista ou registro de nota). É o que alimenta
/// o histórico de recompra — antes ele era incrementado a cada marcação, então marcar/desmarcar
/// um item três vezes contava como três compras e distorcia as sugestões inteligentes.
/// </summary>
public class ShoppingItemsPurchasedEvent : IDomainEvent
{
    public IReadOnlyList<string> ItemNames { get; }
    public string? ActiveProfileId { get; }
    public string? UserId { get; }
    public DateTime OccurredOn { get; init; }

    public ShoppingItemsPurchasedEvent(IReadOnlyList<string> itemNames, string? activeProfileId, string? userId)
    {
        ItemNames = itemNames;
        ActiveProfileId = activeProfileId;
        UserId = userId;
        OccurredOn = DateTime.UtcNow;
    }
}

/// <summary>Compra registrada fora da lista (nota fiscal/OCR ou manual) — só auditoria.</summary>
public class PurchaseRecordedEvent : IDomainEvent
{
    public string ScopeName { get; }
    public int ItemCount { get; }
    public double TotalSpent { get; }
    public string? Source { get; }
    public string? ProfileId { get; }
    public string? UserId { get; }
    public string UserName { get; }
    public DateTime OccurredOn { get; init; }

    public PurchaseRecordedEvent(string scopeName, int itemCount, double totalSpent, string? source, string? profileId, string? userId, string userName)
    {
        ScopeName = scopeName;
        ItemCount = itemCount;
        TotalSpent = totalSpent;
        Source = source;
        ProfileId = profileId;
        UserId = userId;
        UserName = userName;
        OccurredOn = DateTime.UtcNow;
    }
}

public class ShoppingListFinishedEvent : IDomainEvent
{
    public string ListName { get; }
    public int CheckedCount { get; }
    public int TotalCount { get; }
    public string? ProfileId { get; }
    public string? UserId { get; }
    public string UserName { get; }
    public DateTime OccurredOn { get; init; }

    public ShoppingListFinishedEvent(string listName, int checkedCount, int totalCount, string? profileId, string? userId, string userName)
    {
        ListName = listName;
        CheckedCount = checkedCount;
        TotalCount = totalCount;
        ProfileId = profileId;
        UserId = userId;
        UserName = userName;
        OccurredOn = DateTime.UtcNow;
    }
}
