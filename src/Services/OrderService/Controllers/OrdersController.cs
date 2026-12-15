using Contracts.Events;
using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderService.Domain;
using OrderService.DTOs;
using OrderService.Middleware;
using OrderService.Repositories;

namespace OrderService.Controllers;

[ApiController]
[Authorize]
[Route("api/orders")]
public sealed class OrdersController(
    IOrderRepository repository,
    IPublishEndpoint publishEndpoint,
    ILogger<OrdersController> logger) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<List<OrderResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<OrderResponse>>> GetAll(CancellationToken ct)
    {
        Response.Headers["X-Source"] = "Database";
        var entities = await repository.GetAllAsync(ct);
        var orders = entities
            .Select(o => new OrderResponse(o.Id, o.UserId, o.CustomerName, o.ProductName, o.Quantity, o.TotalAmount, o.Status, o.CreatedAt))
            .ToList();

        return Ok(orders);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderResponse>> GetById(Guid id, CancellationToken ct)
    {
        Response.Headers["X-Source"] = "Database";
        var o = await repository.GetByIdAsync(id, ct);
        if (o is null)
        {
            return NotFound();
        }

        return Ok(new OrderResponse(o.Id, o.UserId, o.CustomerName, o.ProductName, o.Quantity, o.TotalAmount, o.Status, o.CreatedAt));
    }

    [HttpPost]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OrderResponse>> Create([FromBody] CreateOrderRequest request, CancellationToken ct)
    {
        var errors = ValidateRequest(request);
        if (errors.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(errors));
        }

        var entity = new Order
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            CustomerName = request.CustomerName.Trim(),
            ProductName = request.ProductName.Trim(),
            Quantity = request.Quantity,
            TotalAmount = request.TotalAmount,
            Status = "Confirmed",
            CreatedAt = DateTime.UtcNow
        };

        await repository.AddAsync(entity, ct);

        var correlationId = HttpContext.Items[CorrelationIdMiddleware.HeaderName]?.ToString();
        await publishEndpoint.Publish(
            new OrderCreatedEvent(entity.Id, entity.UserId, entity.CustomerName, entity.TotalAmount, entity.CreatedAt),
            publishContext =>
            {
                if (Guid.TryParse(correlationId, out var cid))
                {
                    publishContext.CorrelationId = cid;
                }
            },
            ct);

        logger.LogInformation("Created order {OrderId} and published OrderCreatedEvent.", entity.Id);

        var response = new OrderResponse(
            entity.Id,
            entity.UserId,
            entity.CustomerName,
            entity.ProductName,
            entity.Quantity,
            entity.TotalAmount,
            entity.Status,
            entity.CreatedAt);

        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    private static Dictionary<string, string[]> ValidateRequest(CreateOrderRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.UserId == Guid.Empty)
        {
            errors[nameof(request.UserId)] = ["A valid non-empty UserId is required."];
        }
        if (string.IsNullOrWhiteSpace(request.CustomerName))
        {
            errors[nameof(request.CustomerName)] = ["Customer name is required."];
        }
        if (string.IsNullOrWhiteSpace(request.ProductName))
        {
            errors[nameof(request.ProductName)] = ["Product name is required."];
        }
        if (request.Quantity <= 0)
        {
            errors[nameof(request.Quantity)] = ["Quantity must be greater than zero."];
        }
        if (request.TotalAmount <= 0)
        {
            errors[nameof(request.TotalAmount)] = ["Total amount must be greater than zero."];
        }
        return errors;
    }
}
