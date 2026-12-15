using BillingService.Domain;
using BillingService.DTOs;
using BillingService.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingService.Controllers;

[ApiController]
[Authorize]
[Route("api/bills")]
public sealed class BillsController(
    IBillRepository repository,
    ILogger<BillsController> logger) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<List<BillResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<BillResponse>>> GetAll(CancellationToken ct)
    {
        Response.Headers["X-Source"] = "Database";
        var entities = await repository.GetAllAsync(ct);
        var bills = entities
            .Select(b => new BillResponse(b.Id, b.OrderId, b.InvoiceNumber, b.CustomerName, b.Amount, b.Status, b.CreatedAt))
            .ToList();

        return Ok(bills);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<BillResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BillResponse>> GetById(Guid id, CancellationToken ct)
    {
        Response.Headers["X-Source"] = "Database";
        var b = await repository.GetByIdAsync(id, ct);
        if (b is null)
        {
            return NotFound();
        }

        return Ok(new BillResponse(b.Id, b.OrderId, b.InvoiceNumber, b.CustomerName, b.Amount, b.Status, b.CreatedAt));
    }

    [HttpPost]
    [ProducesResponseType<BillResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BillResponse>> Create([FromBody] CreateBillRequest request, CancellationToken ct)
    {
        var errors = ValidateRequest(request);
        if (errors.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(errors));
        }

        var entity = new Bill
        {
            Id = Guid.NewGuid(),
            OrderId = request.OrderId,
            InvoiceNumber = $"INV-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}",
            CustomerName = request.CustomerName.Trim(),
            Amount = request.Amount,
            Status = string.IsNullOrWhiteSpace(request.Status) ? "Pending" : request.Status.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await repository.AddAsync(entity, ct);

        logger.LogInformation("Created bill {BillId} ({InvoiceNumber}).", entity.Id, entity.InvoiceNumber);

        var response = new BillResponse(
            entity.Id,
            entity.OrderId,
            entity.InvoiceNumber,
            entity.CustomerName,
            entity.Amount,
            entity.Status,
            entity.CreatedAt);

        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    private static Dictionary<string, string[]> ValidateRequest(CreateBillRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.OrderId == Guid.Empty)
        {
            errors[nameof(request.OrderId)] = ["A valid non-empty OrderId is required."];
        }
        if (string.IsNullOrWhiteSpace(request.CustomerName))
        {
            errors[nameof(request.CustomerName)] = ["Customer name is required."];
        }
        if (request.Amount <= 0)
        {
            errors[nameof(request.Amount)] = ["Amount must be greater than zero."];
        }
        return errors;
    }
}
