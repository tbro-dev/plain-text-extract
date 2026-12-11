using System.Net;

namespace PlainTextExtractor.Services.Security;

public interface IHostAddressResolver
{
    Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken = default);
}
