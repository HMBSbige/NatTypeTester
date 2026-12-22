namespace STUN.Tests;

public sealed class NoneUdpProxyTest
{
	[Test]
	public async Task ReceiveIgnoresPortUnreachableAsync(CancellationToken cancellationToken)
	{
		using Socket server = UdpSockets.Bind(IPAddress.Loopback, 0);
		await using NoneUdpProxy proxy = new(new IPEndPoint(IPAddress.Loopback, 0));
		await proxy.ConnectAsync(cancellationToken);

		StunMessage request = new StunMessageBuilder().Build();
		await proxy.SendToAsync(request.Bytes, server.GetLocalEndPoint(), cancellationToken);
		(_, IPEndPoint client) = await UdpSockets.ReceiveRequestAsync(server, cancellationToken);
		await proxy.SendToAsync(request.Bytes, UdpSockets.GetClosedEndPoint(), cancellationToken);
		ValueTask<UdpProxyReceiveResult?> pending = proxy.ReceiveFromAsync(new byte[StunMessage.HeaderLength], cancellationToken);
		await server.SendToAsync(request.Bytes, SocketFlags.None, client, cancellationToken);
		await Assert.That((await pending)?.Remote).IsEqualTo(server.GetLocalEndPoint());
	}

	[Test]
	public async Task PacketInformationIsAvailableForDatagramsQueuedBeforeReceiveAsync(CancellationToken cancellationToken)
	{
		using Socket client = Socket.BindUdp(new IPEndPoint(IPAddress.Any, 0));
		using Socket server = UdpSockets.Bind(IPAddress.Loopback, 0);
		IPEndPoint destination = new(IPAddress.Loopback, client.GetLocalEndPoint().Port);
		byte[] buffer = new byte[1];
		await server.SendToAsync(buffer, SocketFlags.None, destination, cancellationToken);
		// Peek leaves the packet queued without enabling packet information as ReceiveMessageFromAsync does.
		await client.ReceiveFromAsync(buffer, SocketFlags.Peek, destination, cancellationToken);
		SocketReceiveMessageFromResult received = await client.ReceiveMessageFromAsync(buffer, SocketFlags.None, destination, cancellationToken);
		await Assert.That(received.PacketInformation.Address).IsEqualTo(destination.Address);
	}
}
