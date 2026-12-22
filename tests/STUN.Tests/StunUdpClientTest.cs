using Microsoft.Extensions.Time.Testing;
using STUN.Server;
using System.Security.Authentication;

namespace STUN.Tests;

public sealed class StunUdpClientTest
{
	private static readonly IPEndPoint Loopback = new(IPAddress.Loopback, 0);

	private static readonly IPEndPoint Mapped = IPEndPoint.Parse("203.0.113.5:40000");

	private static readonly TimeSpan FirstRetry = TimeSpan.FromMilliseconds(500);

	private static readonly ReadOnlyMemory<byte> StrayResponse = TestResponses.Response(new StunMessageBuilder().Build(), IPEndPoint.Parse("198.51.100.9:9")).Bytes;

	[Test]
	public async Task LostDatagramIsRetransmittedWithoutResigningAsync(CancellationToken cancellationToken)
	{
		StunCredential.ShortTerm account = new("alice", "secret");
		FakeTimeProvider time = new();
		using Socket server = UdpSockets.Bind(IPAddress.Loopback, 0);
		ObservingUdpProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunUdpClient client = new(proxy) { TimeProvider = time };
		ValueTask<StunResult5389> query = client.QueryAsync(server.GetLocalEndPoint(), StunTest.Binding, new() { Credential = account }, cancellationToken: cancellationToken);

		(StunMessage first, IPEndPoint source) = await UdpSockets.ReceiveRequestAsync(server, cancellationToken);
		CancellationToken receive = await proxy.WaitForReceiveAsync(cancellationToken);
		await time.AssertCanceledAtAsync(FirstRetry, receive);
		(StunMessage retry, IPEndPoint remote) = await UdpSockets.ReceiveRequestAsync(server, cancellationToken);
		StunReply reply = new StunServer(account).Handle(retry, Mapped, server.GetLocalEndPoint()) ?? throw new InvalidDataException();
		await server.SendToAsync(reply.Message.Bytes, SocketFlags.None, remote, cancellationToken);

		StunResult5389 result = await query;
		await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
		await Assert.That(remote).IsEqualTo(source);
		await Assert.That(retry.Bytes.Span.SequenceEqual(first.Bytes.Span)).IsTrue();
	}

	[Test]
	[Arguments(null)]
	[Arguments("wrong")]
	public async Task RejectedCredentialsAreNotANatResultAsync(string? password, CancellationToken cancellationToken)
	{
		StunServer engine = new(new StunCredential.LongTerm("alice", "secret", "example.org"));
		await using UdpStunServer server = new(Mapped, engine);
		await using StunUdpClient client = new(Loopback);
		StunClientOptions? options = password is null ? null : new() { Credential = new StunCredential.LongTerm("alice", password, "example.org") };

		await Assert.ThrowsAsync<AuthenticationException>(() => client.QueryAsync(server.EndPoint, options: options, cancellationToken: cancellationToken).AsTask());
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestSkipsDatagramsThatAreNotTheResponseAsync([Matrix] bool validStun, CancellationToken cancellationToken)
	{
		using Socket server = UdpSockets.Bind(IPAddress.Loopback, 0);
		using Socket alternate = UdpSockets.Bind(IPAddress.Loopback, 0);
		ObservingUdpProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunUdpClient client = new(proxy) { TimeProvider = new FakeTimeProvider() };
		ValueTask<StunResult5389> query = client.QueryAsync(server.GetLocalEndPoint(), StunTest.Binding, cancellationToken: cancellationToken);

		(StunMessage request, IPEndPoint remote) = await UdpSockets.ReceiveRequestAsync(server, cancellationToken);
		await proxy.WaitForReceiveAsync(cancellationToken);
		await server.SendToAsync(validStun ? StrayResponse : RawStunMessage.NotStun, SocketFlags.None, remote, cancellationToken);
		await proxy.WaitForReceiveAsync(cancellationToken);
		await alternate.SendToAsync(TestResponses.Response(request, Mapped).Bytes, SocketFlags.None, remote, cancellationToken);

		StunResult5389 result = await query;
		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(result.LocalEndPoint).IsEqualTo(remote);
		}
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestFailsAtReceiveTimeoutAsync([Matrix] bool sendStrayResponse, CancellationToken cancellationToken)
	{
		FakeTimeProvider time = new();
		using Socket server = UdpSockets.Bind(IPAddress.Loopback, 0);
		ObservingUdpProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunUdpClient client = new(proxy) { TimeProvider = time, ReceiveTimeout = TimeSpan.FromSeconds(1) };
		ValueTask<StunResult5389> query = client.QueryAsync(server.GetLocalEndPoint(), StunTest.Binding, cancellationToken: cancellationToken);

		await UdpSockets.ReceiveRequestAsync(server, cancellationToken);
		await proxy.WaitForReceiveAsync(cancellationToken);
		time.Advance(FirstRetry);
		(_, IPEndPoint remote) = await UdpSockets.ReceiveRequestAsync(server, cancellationToken);
		CancellationToken receive = await proxy.WaitForReceiveAsync(cancellationToken);
		if (sendStrayResponse)
		{
			time.Advance(FirstRetry / 2);
			await server.SendToAsync(StrayResponse, SocketFlags.None, remote, cancellationToken);
			receive = await proxy.WaitForReceiveAsync(cancellationToken);
		}

		await time.AssertCanceledAtAsync(client.ReceiveTimeout, receive);
		await Assert.That(await query).IsEqualTo(new StunResult5389 { BindingTestResult = BindingTestResult.Fail });
	}

	[Test]
	public async Task QueryThrowsWhenCanceledAsync(CancellationToken cancellationToken)
	{
		using Socket server = UdpSockets.Bind(IPAddress.Loopback, 0);
		ObservingUdpProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunUdpClient client = new(proxy) { TimeProvider = new FakeTimeProvider() };
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

		ValueTask<StunResult5389> query = client.QueryAsync(server.GetLocalEndPoint(), cancellationToken: cts.Token);
		await UdpSockets.ReceiveRequestAsync(server, cancellationToken);
		await proxy.WaitForReceiveAsync(cancellationToken);
		await cts.CancelAsync();
		await Assert.ThrowsAsync<OperationCanceledException>(() => query.AsTask());
	}

	[Test]
	public async Task QueryThrowsTimeoutWhenTheProxyCannotConnectAsync(CancellationToken cancellationToken)
	{
		FakeTimeProvider time = new();
		using Socket server = UdpSockets.Bind(IPAddress.Loopback, 0);
		UnconnectableProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunUdpClient client = new(proxy) { TimeProvider = time };

		ValueTask<StunResult5389> query = client.QueryAsync(server.GetLocalEndPoint(), cancellationToken: cancellationToken);
		CancellationToken connecting = await proxy.Connecting.Task.WaitAsync(cancellationToken);
		await time.AssertCanceledAtAsync(client.ReceiveTimeout, connecting);
		await Assert.ThrowsAsync<TimeoutException>(() => query.AsTask());
	}

	[Test]
	public async Task BindingTestSkipsConnectionResetReportedByProxyAsync(CancellationToken cancellationToken)
	{
		await using UdpStunServer server = new(Mapped);
		ConnectionResetOnceProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunUdpClient client = new(proxy);

		StunResult5389 result = await client.QueryAsync(server.EndPoint, StunTest.Binding, cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
		}
	}

	private sealed class UnconnectableProxy(IUdpProxy inner) : DelegatingUdpProxy(inner)
	{
		public TaskCompletionSource<CancellationToken> Connecting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public override async ValueTask ConnectAsync(CancellationToken cancellationToken = default)
		{
			Connecting.SetResult(cancellationToken);
			await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
		}
	}
}
