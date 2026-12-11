using System.Net;
using System.Net.Sockets;

namespace PlainTextExtractor.Services.Security;

public sealed class UrlSafetyValidator(IHostAddressResolver addressResolver) : IUrlSafetyValidator
{
    public async Task<UrlValidationResult> ValidateAsync(string? url, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return Invalid("Enter a valid absolute HTTP or HTTPS URL.");
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return Invalid("URLs containing user information are not allowed.");
        }

        var host = uri.DnsSafeHost.TrimEnd('.');
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
        {
            return Invalid("Local host names are not allowed.");
        }

        IPAddress[] addresses;
        if (IPAddress.TryParse(host, out var literalAddress))
        {
            addresses = [literalAddress];
        }
        else
        {
            try
            {
                addresses = await addressResolver.ResolveAsync(host, cancellationToken);
            }
            catch (SocketException)
            {
                return Invalid("The URL host could not be resolved.");
            }
        }

        if (addresses.Length == 0)
        {
            return Invalid("The URL host did not resolve to an IP address.");
        }

        if (addresses.Any(address => !IsPublicAddress(address)))
        {
            return Invalid("The URL resolves to a non-public IP address.");
        }

        return new UrlValidationResult(true, ResolvedAddresses: addresses);
    }

    private static UrlValidationResult Invalid(string message) => new(false, message);

    private static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var first = bytes[0];
            var second = bytes[1];
            var third = bytes[2];

            return first != 0 &&
                   first != 10 &&
                   first != 127 &&
                   first < 224 &&
                   !(first == 100 && second is >= 64 and <= 127) &&
                   !(first == 169 && second == 254) &&
                   !(first == 172 && second is >= 16 and <= 31) &&
                   !(first == 192 && second == 0 && (third == 0 || third == 2)) &&
                   !(first == 192 && second == 168) &&
                   !(first == 192 && second == 88 && third == 99) &&
                   !(first == 198 && (second == 18 || second == 19)) &&
                   !(first == 198 && second == 51 && third == 100) &&
                   !(first == 203 && second == 0 && third == 113);
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.ScopeId != 0)
            {
                return false;
            }

            var isGlobalUnicast = (bytes[0] & 0xE0) == 0x20;
            var isDocumentation = bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0D && bytes[3] == 0xB8;
            var isSpecialPurpose = bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] <= 0x01;
            var isSixToFour = bytes[0] == 0x20 && bytes[1] == 0x02;

            return isGlobalUnicast && !isDocumentation && !isSpecialPurpose && !isSixToFour;
        }

        return false;
    }
}
