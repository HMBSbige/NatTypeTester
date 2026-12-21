using STUN.Server;
using System.Diagnostics;
using System.Security.Authentication;

namespace STUN.Tests;

public sealed class StunUdpClientTest
{
	private static readonly IPEndPoint Loopback = new(IPAddress.Loopback, 0);

	private static readonly IPEndPoint Mapped = IPEndPoint.Parse("203.0.113.5:40000");

	private static readonly TimeSpan ShortReceiveTimeout = TimeSpan.FromMilliseconds(500);

	[Test]
	public async Task LostDatagramIsRetransmittedWithoutResigningAsync(CancellationToken cancellationToken)
	{
		StunCredential.ShortTerm account = new("alice", "secret");
		await using UdpStunServer server = UdpStunServer.Responding(Mapped, Interference.None, new StunServer(account));
		DropFirstProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunUdpClient client = new(proxy);

		StunResult5389 result = await client.QueryAsync(server.EndPoint, StunTest.Binding, new() { Credential = account }, cancellationToken: cancellationToken);

		await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
		await Assert.That(proxy.RetriedOriginal).IsTrue();
	}

	[Test]
	[Arguments(null)]
	[Arguments("wrong")]
	public async Task RejectedCredentialsAreNotANatResultAsync(string? password, CancellationToken cancellationToken)
	{
		StunServer engine = new(new StunCredential.LongTerm("alice", "secret", "example.org"));
		await using UdpStunServer server = UdpStunServer.Responding(Mapped, Interference.None, engine);
		await using StunUdpClient client = new(Loopback);
		StunClientOptions? options = password is null ? null : new() { Credential = new StunCredential.LongTerm("alice", password, "example.org") };

		await Assert.ThrowsAsync<AuthenticationException>(() => client.QueryAsync(server.EndPoint, options: options, cancellationToken: cancellationToken).AsTask());
	}

	[Test]
	[Arguments(Interference.StrayResponse)]
	[Arguments(Interference.NotStun)]
	public async Task BindingTestSkipsDatagramsThatAreNotTheResponseAsync(Interference interference, CancellationToken cancellationToken)
	{
		await using UdpStunServer server = UdpStunServer.Responding(Mapped, interference);
		await using StunUdpClient client = new(Loopback);

		StunResult5389 result = await client.QueryAsync(server.EndPoint, StunTest.Binding, cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
		}
	}

	[Test]
	[Arguments(Interference.None)]
	[Arguments(Interference.StrayResponse)]
	public async Task BindingTestFailsAtReceiveTimeoutAsync(Interference interference, CancellationToken cancellationToken)
	{
		await using UdpStunServer server = UdpStunServer.Unresponsive(interference);
		await using StunUdpClient client = new(Loopback) { ReceiveTimeout = ShortReceiveTimeout };

		long start = Stopwatch.GetTimestamp();
		StunResult5389 result = await client.QueryAsync(server.EndPoint, StunTest.Binding, cancellationToken: cancellationToken);
		TimeSpan elapsed = Stopwatch.GetElapsedTime(start);

		using (Assert.Multiple())
		{
			await Assert.That(result).IsEqualTo(new StunResult5389
			{
				BindingTestResult = BindingTestResult.Fail
			});
			// The wait does not end early (with slack for coarse timers), and unrelated datagrams restarting it would trip [Timeout]
			await Assert.That(elapsed).IsGreaterThanOrEqualTo(ShortReceiveTimeout / 2);
		}
	}

	[Test]
	public async Task QueryThrowsWhenCanceledAsync(CancellationToken cancellationToken)
	{
		await using UdpStunServer server = UdpStunServer.Unresponsive(Interference.None);
		await using StunUdpClient client = new(Loopback) { ReceiveTimeout = TimeSpan.FromSeconds(30) };
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		cts.CancelAfter(TimeSpan.FromMilliseconds(200));

		await Assert.ThrowsAsync<OperationCanceledException>(() => client.QueryAsync(server.EndPoint, cancellationToken: cts.Token).AsTask());
	}

	[Test]
	public async Task QueryThrowsTimeoutWhenTheProxyCannotConnectAsync(CancellationToken cancellationToken)
	{
		await using UdpStunServer server = UdpStunServer.Unresponsive(Interference.None);
		UnconnectableProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunUdpClient client = new(proxy) { ReceiveTimeout = ShortReceiveTimeout };

		await Assert.ThrowsAsync<TimeoutException>(() => client.QueryAsync(server.EndPoint, cancellationToken: cancellationToken).AsTask());
	}

	[Test]
	public async Task BindingTestSkipsConnectionResetReportedByProxyAsync(CancellationToken cancellationToken)
	{
		await using UdpStunServer server = UdpStunServer.Responding(Mapped, Interference.None);
		ConnectionResetOnceProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunUdpClient client = new(proxy);

		StunResult5389 result = await client.QueryAsync(server.EndPoint, StunTest.Binding, cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
		}
	}

	[Test]
	public async Task BindingTestAcceptsResponseThatArrivesBeforeReceiveAsync(CancellationToken cancellationToken)
	{
		await using UdpStunServer server = UdpStunServer.Responding(Mapped, Interference.None);
		LateReceiveProxy proxy = new(new NoneUdpProxy(Loopback), server);
		await using StunUdpClient client = new(proxy);

		StunResult5389 result = await client.QueryAsync(server.EndPoint, StunTest.Binding, cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(result.LocalEndPoint).IsEqualTo(server.LastClient);
		}
	}

	private sealed class DropFirstProxy(IUdpProxy inner) : DelegatingUdpProxy(inner)
	{
		private ReadOnlyMemory<byte> _lost;

		public bool RetriedOriginal { get; private set; }

		public override ValueTask SendToAsync(ReadOnlyMemory<byte> datagram, IPEndPoint remote, CancellationToken cancellationToken = default)
		{
			if (_lost.IsEmpty)
			{
				_lost = datagram;
				return default;
			}

			RetriedOriginal = _lost.Span.SequenceEqual(datagram.Span);
			return base.SendToAsync(datagram, remote, cancellationToken);
		}
	}

	private sealed class UnconnectableProxy(IUdpProxy inner) : DelegatingUdpProxy(inner)
	{
		public override async ValueTask ConnectAsync(CancellationToken cancellationToken = default)
		{
			await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
		}
	}
}
