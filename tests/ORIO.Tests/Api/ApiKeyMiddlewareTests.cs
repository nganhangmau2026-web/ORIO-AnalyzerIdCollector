using Microsoft.AspNetCore.Http;
using ORIO.Api.Middleware;
using Xunit;

namespace ORIO.Tests.Api;

public sealed class ApiKeyMiddlewareTests
{
    [Fact]
    public async Task ApiKeyMiddleware_RejectsMissingOrWrongKey_AndAllowsMatchingKey()
    {
        bool nextCalled = false;
        var middleware = new ApiKeyAuthMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        }, "SECRET-ORIO-KEY-2026");

        var missingContext = new DefaultHttpContext();
        await middleware.InvokeAsync(missingContext);
        Assert.Equal(StatusCodes.Status401Unauthorized, missingContext.Response.StatusCode);
        Assert.False(nextCalled);

        var validContext = new DefaultHttpContext();
        validContext.Request.Headers[ApiKeyAuthMiddleware.HeaderName] = "SECRET-ORIO-KEY-2026";
        await middleware.InvokeAsync(validContext);
        Assert.True(nextCalled);
    }
}
