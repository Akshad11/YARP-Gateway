using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using ProductService.Domain;
using ProductService.DTOs;
using ProductService.Repositories;

namespace ProductService.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductsController(
    IProductRepository repository,
    IDistributedCache cache,
    ILogger<ProductsController> logger) : ControllerBase
{
    private const string ProductsCacheKey = "products:all";

    [HttpGet]
    [ProducesResponseType<List<ProductResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ProductResponse>>> GetAll(CancellationToken ct)
    {
        var cachedJson = await cache.GetStringAsync(ProductsCacheKey, ct);
        if (!string.IsNullOrEmpty(cachedJson))
        {
            Response.Headers["X-Source"] = "Cache";
            logger.LogInformation("Serving products from Redis cache.");
            var cachedProducts = JsonSerializer.Deserialize<List<ProductResponse>>(cachedJson) ?? [];
            return Ok(cachedProducts);
        }

        var entities = await repository.GetAllAsync(ct);
        var products = entities
            .Select(p => new ProductResponse(p.Id, p.Name, p.Category, p.Price, p.StockQuantity, p.CreatedAt))
            .ToList();

        var serialized = JsonSerializer.Serialize(products);
        await cache.SetStringAsync(
            ProductsCacheKey,
            serialized,
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60) },
            ct);

        Response.Headers["X-Source"] = "Database";
        logger.LogInformation("Serving {Count} products from PostgreSQL and caching in Redis.", products.Count);
        return Ok(products);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductResponse>> GetById(Guid id, CancellationToken ct)
    {
        Response.Headers["X-Source"] = "Database";
        var p = await repository.GetByIdAsync(id, ct);
        if (p is null)
        {
            return NotFound();
        }

        return Ok(new ProductResponse(p.Id, p.Name, p.Category, p.Price, p.StockQuantity, p.CreatedAt));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProductResponse>> Create([FromBody] CreateProductRequest request, CancellationToken ct)
    {
        var errors = ValidateRequest(request);
        if (errors.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(errors));
        }

        var entity = new Product
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Category = request.Category.Trim(),
            Price = request.Price,
            StockQuantity = request.StockQuantity,
            CreatedAt = DateTime.UtcNow
        };

        await repository.AddAsync(entity, ct);
        await cache.RemoveAsync(ProductsCacheKey, ct);

        logger.LogInformation("Created product {ProductId} and invalidated Redis cache.", entity.Id);

        var response = new ProductResponse(
            entity.Id,
            entity.Name,
            entity.Category,
            entity.Price,
            entity.StockQuantity,
            entity.CreatedAt);

        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    private static Dictionary<string, string[]> ValidateRequest(CreateProductRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors[nameof(request.Name)] = ["Product name is required."];
        }
        if (string.IsNullOrWhiteSpace(request.Category))
        {
            errors[nameof(request.Category)] = ["Category is required."];
        }
        if (request.Price <= 0)
        {
            errors[nameof(request.Price)] = ["Price must be greater than zero."];
        }
        if (request.StockQuantity < 0)
        {
            errors[nameof(request.StockQuantity)] = ["Stock quantity cannot be negative."];
        }
        return errors;
    }
}
