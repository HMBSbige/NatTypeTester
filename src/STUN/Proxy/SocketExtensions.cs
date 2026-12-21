using System.Net;
using System.Net.Sockets;

namespace STUN.Proxy;

internal static class SocketExtensions
{
	// SIO_UDP_CONNRESET = _WSAIOW(IOC_VENDOR, 12)
	private const int SioUdpConnReset = -1744830452;

	extension(Socket)
	{
		public static Socket BindUdp(IPEndPoint localEndPoint)
		{
			Socket socket = new(localEndPoint.AddressFamily, SocketType.Dgram, ProtocolType.Udp);

			try
			{
				if (OperatingSystem.IsWindows())
				{
					// ICMP port unreachable must not abort receiving unrelated datagrams.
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
			return socket.LocalEndPoint as IPEndPoint ?? throw new InvalidOperationException("Socket is not bound.");
		}
	}
}
