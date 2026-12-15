namespace Contracts.Events;

public sealed record OrderCreatedEvent(
    Guid OrderId,
    Guid UserId,
    string CustomerName,
    decimal TotalAmount,
    DateTime CreatedAt);
