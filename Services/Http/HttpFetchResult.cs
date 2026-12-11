using System.Net;

namespace PlainTextExtractor.Services.Http;

public sealed record HttpFetchResult(HttpStatusCode StatusCode, string? Content, Uri? RedirectLocation);
