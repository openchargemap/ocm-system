using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace OCM.Import.Misc
{
    /// <summary>
    /// Creates http handlers for fetching user submitted feed urls, which can only connect to public internet
    /// addresses. The address is checked as each connection is made, so it also covers redirects, urls supplied
    /// by the feed itself and host names which resolve to an internal address.
    /// </summary>
    public static class PublicNetworkHttpHandler
    {
        private static readonly IPNetwork[] BlockedNetworks = new[]
        {
            "0.0.0.0/8",
            "10.0.0.0/8",
            "100.64.0.0/10",
            "127.0.0.0/8",
            "169.254.0.0/16", // link local, includes cloud metadata services
            "172.16.0.0/12",
            "192.0.0.0/24",
            "192.0.2.0/24",
            "192.88.99.0/24",
            "192.168.0.0/16",
            "198.18.0.0/15",
            "198.51.100.0/24",
            "203.0.113.0/24",
            "224.0.0.0/4",
            "240.0.0.0/4",
            "168.63.129.16/32", // Azure platform services, only reachable from inside Azure
            "2001::/23", // includes Teredo, which embeds an IPv4 address
            "2001:db8::/32",
            "2002::/16" // 6to4, which embeds an IPv4 address
        }.Select(IPNetwork.Parse).ToArray();

        private static readonly IPNetwork GlobalUnicastIPv6 = IPNetwork.Parse("2000::/3");

        public static SocketsHttpHandler Create()
        {
            return new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,

                // a proxy would make the connection on our behalf, so the address could not be checked
                UseProxy = false,
                ConnectCallback = ConnectAsync
            };
        }

        /// <summary>
        /// True if the address is on the public internet, rather than this machine or a private network.
        /// </summary>
        public static bool IsPublicAddress(IPAddress address)
        {
            if (address == null)
            {
                return false;
            }

            if (address.IsIPv4MappedToIPv6)
            {
                address = address.MapToIPv4();
            }

            if (address.AddressFamily == AddressFamily.InterNetworkV6 && !GlobalUnicastIPv6.Contains(address))
            {
                return false;
            }

            return !BlockedNetworks.Any(network => network.Contains(address));
        }

        private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
        {
            var host = context.DnsEndPoint.Host;
            var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);

            if (addresses.Length == 0 || !addresses.All(IsPublicAddress))
            {
                throw new HttpRequestException($"{host} is not a public internet address.");
            }

            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

            try
            {
                // connect to the addresses which were checked, a second lookup could return something else
                await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    }
}
