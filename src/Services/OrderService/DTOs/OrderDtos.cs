namespace OrderService.DTOs;

public sealed record OrderResponse(
    Guid Id,
    Guid UserId,
    string CustomerName,
    string ProductName,
    int Quantity,
    decimal TotalAmount,
    string Status,
    DateTime CreatedAt);

public sealed record CreateOrderRequest(
    Guid UserId,
    string CustomerName,
    string ProductName,
    int Quantity,
    decimal TotalAmount);
