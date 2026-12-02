using System.Diagnostics;

namespace STUN.Tests;

public sealed class StunClient5389UDPTest
{
	private static readonly IPEndPoint Loopback = new(IPAddress.Loopback, 0);

	private static readonly IPEndPoint Mapped = IPEndPoint.Parse(@"203.0.113.5:40000");

	private static readonly TimeSpan ShortReceiveTimeout = TimeSpan.FromMilliseconds(500);

	[Test]
	[Arguments(Interference.StrayResponse)]
	[Arguments(Interference.NotStun)]
	public async Task BindingTestSkipsDatagramsThatAreNotTheResponseAsync(Interference interference, CancellationToken cancellationToken)
	{
		await using UdpStunServer server = UdpStunServer.Responding(Mapped, interference);
		await using StunClient5389UDP client = new(server.EndPoint, Loopback);

		StunResult5389 result = await client.BindingTestAsync(cancellationToken: cancellationToken);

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
		await using StunClient5389UDP client = new(server.EndPoint, Loopback) { ReceiveTimeout = ShortReceiveTimeout };

		long start = Stopwatch.GetTimestamp();
		StunResult5389 result = await client.BindingTestAsync(cancellationToken: cancellationToken);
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

	// A canceled request is not an unanswered one, which would conclude Fail as if the server were silent
	[Test]
	public async Task QueryThrowsWhenCanceledAsync(CancellationToken cancellationToken)
	{
		await using UdpStunServer server = UdpStunServer.Unresponsive(Interference.None);
		// Outlasts the test timeout, so only the cancellation can end the request in time
		await using StunClient5389UDP client = new(server.EndPoint, Loopback) { ReceiveTimeout = TimeSpan.FromSeconds(30) };
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		cts.CancelAfter(TimeSpan.FromMilliseconds(200));

		await Assert.That(async () => await client.QueryAsync(cancellationToken: cts.Token)).Throws<OperationCanceledException>();
	}

	// Without a connected proxy the test has no result, so this is neither an unanswered request nor a cancellation
	[Test]
	public async Task QueryThrowsTimeoutWhenTheProxyCannotConnectAsync(CancellationToken cancellationToken)
	{
		await using UdpStunServer server = UdpStunServer.Unresponsive(Interference.None);
		await using UnconnectableProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunClient5389UDP client = new(server.EndPoint, proxy) { ReceiveTimeout = ShortReceiveTimeout };

		await Assert.That(async () => await client.QueryAsync(cancellationToken: cancellationToken)).Throws<TimeoutException>();
	}

	[Test]
	public async Task BindingTestSkipsConnectionResetReportedByProxyAsync(CancellationToken cancellationToken)
	{
		await using UdpStunServer server = UdpStunServer.Responding(Mapped, Interference.None);
		await using ConnectionResetOnceProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunClient5389UDP client = new(server.EndPoint, proxy);

		StunResult5389 result = await client.BindingTestAsync(cancellationToken: cancellationToken);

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
		await using LateReceiveProxy proxy = new(new NoneUdpProxy(Loopback), server);
		await using StunClient5389UDP client = new(server.EndPoint, proxy);

		StunResult5389 result = await client.BindingTestAsync(cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(result.LocalEndPoint).IsEqualTo(server.LastClient);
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
