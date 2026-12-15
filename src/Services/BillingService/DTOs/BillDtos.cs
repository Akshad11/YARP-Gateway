namespace BillingService.DTOs;

public sealed record BillResponse(
    Guid Id,
    Guid OrderId,
    string InvoiceNumber,
    string CustomerName,
    decimal Amount,
    string Status,
    DateTime CreatedAt);

public sealed record CreateBillRequest(
    Guid OrderId,
    string CustomerName,
    decimal Amount,
    string? Status);
