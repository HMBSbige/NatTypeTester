namespace STUN.Tests;

public sealed class NoneUdpProxyTest
{
	private static readonly TimeSpan ReceiveTimeout = TimeSpan.FromMilliseconds(500);

	[Test]
	public async Task ReceiveIgnoresPortUnreachableAsync(CancellationToken cancellationToken)
	{
		IPEndPoint closed = UdpSockets.GetClosedEndPoint();
		await using NoneUdpProxy proxy = new(new IPEndPoint(IPAddress.Loopback, 0));
		await proxy.ConnectAsync(cancellationToken);

		await proxy.SendToAsync(new byte[StunMessage.HeaderLength], closed, cancellationToken);

		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		cts.CancelAfter(ReceiveTimeout);

		// By default, Windows reports ICMP port unreachable as ConnectionReset on the next receive;
		// on other platforms, an unconnected UDP socket just keeps waiting
		await Assert.ThrowsAsync<OperationCanceledException>(() => proxy.ReceiveFromAsync(new byte[0x10000], cts.Token).AsTask());
	}
}
