using ApiGateway.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiGateway.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/gateway")]
public sealed class GatewayController(
    GatewayTelemetryService telemetry,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration) : ControllerBase
{
    [HttpGet("usage")]
    public async Task<IActionResult> GetUsage(CancellationToken ct) =>
        Ok(await telemetry.GetUsageSnapshotAsync(ct));

    [HttpGet("keys")]
    public async Task<ActionResult<List<ApiKeySummary>>> ListKeys(CancellationToken ct) =>
        Ok(await telemetry.ListKeysAsync(ct));

    [HttpPost("keys")]
    public async Task<ActionResult<CreateApiKeyResponse>> CreateKey([FromBody] CreateApiKeyRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(request.Name)] = ["API key name is required."]
            }));
        }

        var created = await telemetry.CreateKeyAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpDelete("keys/{id:guid}")]
    public async Task<IActionResult> RevokeKey(Guid id, CancellationToken ct) =>
        await telemetry.RevokeKeyAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("health-summary")]
    [AllowAnonymous]
    public async Task<IActionResult> HealthSummary(CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(3);

        var clusters = new (string Name, string? BaseUrl)[]
        {
            ("Gateway", null),
            ("Products", configuration["ReverseProxy:Clusters:product-cluster:Destinations:destination1:Address"]),
            ("Users", configuration["ReverseProxy:Clusters:user-cluster:Destinations:destination1:Address"]),
            ("Orders", configuration["ReverseProxy:Clusters:order-cluster:Destinations:destination1:Address"]),
            ("Bills", configuration["ReverseProxy:Clusters:billing-cluster:Destinations:destination1:Address"])
        };

        var results = await Task.WhenAll(clusters.Select(async c =>
        {
            if (c.BaseUrl is null) return new { name = c.Name, status = "Healthy" };
            try
            {
                var res = await client.GetAsync($"{c.BaseUrl.TrimEnd('/')}/health", ct);
                return new { name = c.Name, status = res.IsSuccessStatusCode ? "Healthy" : "Unhealthy" };
            }
            catch
            {
                return new { name = c.Name, status = "Down" };
            }
        }));

        return Ok(results);
    }
}
