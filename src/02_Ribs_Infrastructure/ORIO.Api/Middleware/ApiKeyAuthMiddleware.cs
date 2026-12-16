using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace ORIO.Api.Middleware;

public sealed class ApiKeyAuthMiddleware
{
    public const string HeaderName = "X-ORIO-API-KEY";

    private readonly RequestDelegate _next;
    private readonly string? _expectedApiKey;

    public ApiKeyAuthMiddleware(RequestDelegate next, string? expectedApiKey)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _expectedApiKey = expectedApiKey;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (string.IsNullOrWhiteSpace(_expectedApiKey))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        if (!context.Request.Headers.TryGetValue(HeaderName, out var providedValues))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Missing X-ORIO-API-KEY header.").ConfigureAwait(false);
            return;
        }

        string provided = providedValues.ToString();
        byte[] expectedBytes = Encoding.UTF8.GetBytes(_expectedApiKey);
        byte[] providedBytes = Encoding.UTF8.GetBytes(provided);

        bool match = expectedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);

        if (!match)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Invalid API Key.").ConfigureAwait(false);
            return;
        }

        await _next(context).ConfigureAwait(false);
    }
}
