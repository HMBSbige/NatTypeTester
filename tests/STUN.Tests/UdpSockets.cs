namespace STUN.Tests;

internal static class UdpSockets
{
	public static Socket Bind(IPAddress address, int port)
	{
		Socket socket = new(address.AddressFamily, SocketType.Dgram, ProtocolType.Udp);

		try
		{
			socket.Bind(new IPEndPoint(address, port));
			return socket;
		}
		catch
		{
			socket.Dispose();
			throw;
		}
	}

	public static async Task<(StunMessage Request, IPEndPoint Client)> ReceiveRequestAsync(Socket socket, CancellationToken cancellationToken)
	{
		byte[] buffer = new byte[ushort.MaxValue];
		SocketReceiveFromResult received = await socket.ReceiveFromAsync(buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0), cancellationToken);
		if (!StunMessage.TryParse(buffer.AsSpan(0, received.ReceivedBytes), out StunMessage? request) || request.Type is not StunMessageType.BindingRequest)
		{
			throw new InvalidDataException("Expected a STUN Binding request.");
		}

		return (request, (IPEndPoint)received.RemoteEndPoint);
	}

	public static IPEndPoint GetClosedEndPoint()
	{
		using Socket socket = Bind(IPAddress.Loopback, 0);
		return socket.GetLocalEndPoint();
	}
}
