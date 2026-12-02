using System.Net;
using System.Net.Sockets;

namespace STUN.Proxy;

internal static class SocketExtensions
{
	/// <summary>
	/// SIO_UDP_CONNRESET, i.e. _WSAIOW(IOC_VENDOR, 12)
	/// </summary>
	private const int SioUdpConnReset = -1744830452;

	extension(Socket)
	{
		/// <summary>
		/// Creates a UDP socket bound to <paramref name="localEndPoint"/>, whose received datagrams carry their destination address.
		/// </summary>
		/// <remarks>
		/// On Windows, the socket does not report ICMP port unreachable messages as <see cref="SocketError.ConnectionReset"/>,
		/// so that a closed port looks like a peer that does not respond, as it does on other platforms.
		/// </remarks>
		public static Socket BindUdp(IPEndPoint localEndPoint)
		{
			Socket socket = new(localEndPoint.AddressFamily, SocketType.Dgram, ProtocolType.Udp);

			try
			{
				if (OperatingSystem.IsWindows())
				{
					socket.IOControl(SioUdpConnReset, [0, 0, 0, 0], null);
				}

				socket.Bind(localEndPoint);

				// .NET only enables this on the first ReceiveMessageFrom, so a response that arrives before then would carry no destination address
				SocketOptionLevel level = socket.AddressFamily is AddressFamily.InterNetworkV6 ? SocketOptionLevel.IPv6 : SocketOptionLevel.IP;
				socket.SetSocketOption(level, SocketOptionName.PacketInformation, true);

				return socket;
			}
			catch
			{
				socket.Dispose();
				throw;
			}
		}
	}

	extension(Socket socket)
	{
		public IPEndPoint GetLocalEndPoint()
		{
			return socket.LocalEndPoint as IPEndPoint ?? throw new InvalidOperationException(@"Socket is not bound.");
		}
	}
}
