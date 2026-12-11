using System.Security.Claims;
using System.Net;
using Microsoft.AspNetCore.Http;
using PlainTextExtractor.Services.RateLimiting;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class RequestPartitionKeyTests
{
    [Fact]
    public void Get_UsesAuthenticatedUserId()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.10");
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim(ClaimTypes.Name, "test-user")
        ], "test"));

        var key = RequestPartitionKey.Get(context);

        Assert.Equal("user:user-123", key);
    }

    [Fact]
    public void Get_UsesAuthenticatedUserNameWhenIdIsUnavailable()
    {
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
        [new Claim(ClaimTypes.Name, "test-user")], "test"));

        var key = RequestPartitionKey.Get(context);

        Assert.Equal("user:test-user", key);
    }

    [Fact]
    public void Get_UsesRemoteIpForAnonymousUser()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.5");

        var key = RequestPartitionKey.Get(context);

        Assert.Equal("ip:203.0.113.5", key);
    }

    [Fact]
    public void Get_UsesUnknownIpPartitionWhenRemoteAddressIsMissing()
    {
        var key = RequestPartitionKey.Get(new DefaultHttpContext());

        Assert.Equal("ip:unknown", key);
    }

    [Fact]
    public void Get_RejectsNullContext()
    {
        Assert.Throws<ArgumentNullException>(() => RequestPartitionKey.Get(null!));
    }
}
