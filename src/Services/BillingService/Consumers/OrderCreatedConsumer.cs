using BillingService.Domain;
using BillingService.Repositories;
using Contracts.Events;
using MassTransit;

namespace BillingService.Consumers;

public sealed class OrderCreatedConsumer(
    IBillRepository repository,
    ILogger<OrderCreatedConsumer> logger) : IConsumer<OrderCreatedEvent>
{
    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        var correlationId = context.CorrelationId?.ToString() ?? Guid.NewGuid().ToString();
        using var _ = logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId });

        var message = context.Message;
        var invoiceNumber = $"INV-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";

        var bill = new Bill
        {
            Id = Guid.NewGuid(),
            UserId = message.UserId,
            OrderId = message.OrderId,
            InvoiceNumber = invoiceNumber,
            CustomerName = message.CustomerName,
            Amount = message.TotalAmount,
            Status = "Pending",
            CreatedAt = DateTime.UtcNow
        };

        await repository.AddAsync(bill, context.CancellationToken);

        logger.LogInformation(
            "Consumed OrderCreatedEvent for Order {OrderId} (CorrelationId: {CorrelationId}). Generated Invoice {InvoiceNumber}.",
            message.OrderId,
            correlationId,
            invoiceNumber);
    }
}
