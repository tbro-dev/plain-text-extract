using System.Net;

namespace PlainTextExtractor.Services.Http;

internal static class ValidatedAddressHttpRequestOptions
{
    public static readonly HttpRequestOptionsKey<IPAddress[]> Addresses = new("ValidatedAddresses");
}
