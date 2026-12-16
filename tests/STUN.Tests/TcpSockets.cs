namespace STUN.Tests;

internal static class TcpSockets
{
	public static IPEndPoint GetClosedEndPoint()
	{
		using TcpListener listener = new(IPAddress.Loopback, 0);
		listener.Start();
		return (IPEndPoint)listener.LocalEndpoint;
	}
}
