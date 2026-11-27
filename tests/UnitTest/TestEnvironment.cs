using Dns.Net;
using Dns.Net.Abstractions;
using System.Net;
using System.Net.Sockets;

namespace UnitTest;

public static class TestEnvironment
{
	public const string StunServerHost = "stun.fitauto.ru";

	public static bool IsCI => bool.TryParse(Environment.GetEnvironmentVariable("CI"), out bool isCi) && isCi;

	public static async ValueTask<(IPEndPoint Server, IPEndPoint Local)> ResolveStunEndPointsAsync(string hostname, ushort port, CancellationToken cancellationToken)
	{
		await using SystemDnsClient client = new();
		IPAddress[] addresses = await client.GetHostAddressesAsync(hostname, cancellationToken);
		IPAddress address = addresses.Length > 0 ? addresses[0] : throw new SocketException((int)SocketError.NoData);
		IPAddress local = address.AddressFamily is AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any;
		return (new IPEndPoint(address, port), new IPEndPoint(local, 0));
	}
}
