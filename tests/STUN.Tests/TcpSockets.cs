namespace STUN.Tests;

internal static class TcpSockets
{
	public static IPEndPoint GetClosedEndPoint()
	{
		using TcpClient client = new(new IPEndPoint(IPAddress.Loopback, 0));
		return client.Client.GetLocalEndPoint();
	}
}
