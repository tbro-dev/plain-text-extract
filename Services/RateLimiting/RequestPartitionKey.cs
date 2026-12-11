using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace PlainTextExtractor.Services.RateLimiting;

public static class RequestPartitionKey
{
    public static string Get(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.User.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrWhiteSpace(userId))
            {
                return $"user:{userId}";
            }

            var userName = context.User.Identity.Name;
            if (!string.IsNullOrWhiteSpace(userName))
            {
                return $"user:{userName}";
            }
        }

        return context.Connection.RemoteIpAddress is { } remoteIpAddress
            ? $"ip:{remoteIpAddress}"
            : "ip:unknown";
    }
}
