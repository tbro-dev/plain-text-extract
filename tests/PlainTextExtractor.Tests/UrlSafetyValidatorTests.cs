using System.Net;
using System.Net.Sockets;
using PlainTextExtractor.Services.Security;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class UrlSafetyValidatorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("ftp://example.com/file")]
    [InlineData("not a url")]
    public async Task ValidateAsync_RejectsInvalidOrUnsupportedUrls(string? url)
    {
        var validator = CreateValidator();

        var result = await validator.ValidateAsync(url);

        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
    }

    [Theory]
    [InlineData("http://localhost")]
    [InlineData("https://service.localhost/path")]
    [InlineData("http://printer.local")]
    public async Task ValidateAsync_RejectsLocalHostNames(string url)
    {
        var resolver = new FakeHostAddressResolver();
        var validator = new UrlSafetyValidator(resolver);

        var result = await validator.ValidateAsync(url);

        Assert.False(result.IsValid);
        Assert.Empty(resolver.RequestedHosts);
    }

    [Theory]
    [InlineData("10.1.2.3")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.254")]
    [InlineData("192.168.1.1")]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.10.20")]
    [InlineData("100.64.0.1")]
    [InlineData("0.1.2.3")]
    [InlineData("224.0.0.1")]
    [InlineData("240.0.0.1")]
    [InlineData("::1")]
    [InlineData("fc00::1")]
    [InlineData("fe80::1")]
    [InlineData("::ffff:192.168.1.1")]
    public async Task ValidateAsync_RejectsNonPublicIpLiterals(string address)
    {
        var validator = CreateValidator();
        var host = address.Contains(':') ? $"[{address}]" : address;

        var result = await validator.ValidateAsync($"http://{host}");

        Assert.False(result.IsValid);
        Assert.Contains("non-public", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("10.0.0.2")]
    [InlineData("172.20.1.1")]
    [InlineData("192.168.0.5")]
    [InlineData("169.254.1.1")]
    public async Task ValidateAsync_RejectsDnsNamesResolvingToPrivateAddresses(string address)
    {
        var resolver = new FakeHostAddressResolver(IPAddress.Parse(address));
        var validator = new UrlSafetyValidator(resolver);

        var result = await validator.ValidateAsync("https://example.test/article");

        Assert.False(result.IsValid);
        Assert.Contains("non-public", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["example.test"], resolver.RequestedHosts);
    }

    [Fact]
    public async Task ValidateAsync_RejectsHostWithMixedPublicAndPrivateAddresses()
    {
        var resolver = new FakeHostAddressResolver(IPAddress.Parse("8.8.8.8"), IPAddress.Parse("10.0.0.1"));
        var validator = new UrlSafetyValidator(resolver);

        var result = await validator.ValidateAsync("https://example.test");

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task ValidateAsync_AcceptsHostWhenAllAddressesArePublic()
    {
        var expectedAddresses = new[] { IPAddress.Parse("8.8.8.8"), IPAddress.Parse("2606:4700:4700::1111") };
        var resolver = new FakeHostAddressResolver(expectedAddresses);
        var validator = new UrlSafetyValidator(resolver);

        var result = await validator.ValidateAsync("https://example.test/article");

        Assert.True(result.IsValid);
        Assert.Equal(expectedAddresses, result.ResolvedAddresses);
    }

    [Fact]
    public async Task ValidateAsync_RejectsHostWhenDnsReturnsNoAddresses()
    {
        var validator = CreateValidator();

        var result = await validator.ValidateAsync("https://example.test");

        Assert.False(result.IsValid);
        Assert.Contains("did not resolve", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ValidateAsync_ReportsDnsResolutionFailure()
    {
        var validator = new UrlSafetyValidator(new FakeHostAddressResolver(throwOnResolve: true));

        var result = await validator.ValidateAsync("https://example.test");

        Assert.False(result.IsValid);
        Assert.Contains("could not be resolved", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ValidateAsync_RejectsUrlsContainingUserInformation()
    {
        var validator = CreateValidator();

        var result = await validator.ValidateAsync("https://user:password@example.test");

        Assert.False(result.IsValid);
        Assert.Contains("user information", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    private static UrlSafetyValidator CreateValidator() => new(new FakeHostAddressResolver());

    private sealed class FakeHostAddressResolver : IHostAddressResolver
    {
        private readonly IPAddress[] _addresses;
        private readonly bool _throwOnResolve;

        public FakeHostAddressResolver(params IPAddress[] addresses)
        {
            _addresses = addresses;
        }

        public FakeHostAddressResolver(bool throwOnResolve)
        {
            _addresses = [];
            _throwOnResolve = throwOnResolve;
        }

        public List<string> RequestedHosts { get; } = [];

        public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken = default)
        {
            RequestedHosts.Add(host);

            return _throwOnResolve
                ? Task.FromException<IPAddress[]>(new SocketException((int)SocketError.HostNotFound))
                : Task.FromResult(_addresses);
        }
    }
}
