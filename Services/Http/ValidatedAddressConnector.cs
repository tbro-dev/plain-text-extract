using System.Net;
using System.Net.Sockets;

namespace PlainTextExtractor.Services.Http;

internal static class ValidatedAddressConnector
{
    public static async ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        if (!context.InitialRequestMessage.Options.TryGetValue(ValidatedAddressHttpRequestOptions.Addresses, out var addresses) ||
            addresses.Length == 0)
        {
            throw new HttpRequestException("A request cannot connect without validated destination addresses.");
        }

        SocketException? lastSocketException = null;
        foreach (var address in addresses)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
            {
                NoDelay = true
            };

            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException exception)
            {
                lastSocketException = exception;
                socket.Dispose();
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        throw new HttpRequestException("Could not connect to any validated destination address.", lastSocketException);
    }
}
