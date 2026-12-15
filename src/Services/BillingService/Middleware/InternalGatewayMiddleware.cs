using System.Security.Cryptography;
using System.Text;

namespace BillingService.Middleware;

public sealed class InternalGatewayMiddleware(RequestDelegate next, IConfiguration configuration)
{
    public const string HeaderName = "X-Internal-Gateway-Secret";

    public async Task InvokeAsync(HttpContext context)
    {
        var expected = configuration["Gateway:InternalSecret"];
        if (!string.IsNullOrEmpty(expected) && context.Request.Path.StartsWithSegments("/api"))
        {
            var actual = context.Request.Headers[HeaderName].FirstOrDefault() ?? string.Empty;
            var match = actual.Length == expected.Length &&
                        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(actual), Encoding.UTF8.GetBytes(expected));
            if (!match)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new
                {
                    title = "Forbidden",
                    status = 403,
                    detail = "Direct access to downstream microservice is forbidden. Route requests through ApiGateway."
                });
                return;
            }
        }

        await next(context);
    }
}
