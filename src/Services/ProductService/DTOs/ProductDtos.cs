namespace ProductService.DTOs;

public sealed record ProductResponse(
    Guid Id,
    string Name,
    string Category,
    decimal Price,
    int StockQuantity,
    DateTime CreatedAt);

public sealed record CreateProductRequest(
    string Name,
    string Category,
    decimal Price,
    int StockQuantity);
