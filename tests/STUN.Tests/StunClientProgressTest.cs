using TUnit.Assertions.Enums;

namespace STUN.Tests;

public sealed class StunClientProgressTest
{
	private static readonly IPEndPoint Loopback = new(IPAddress.Loopback, 0);

	private static readonly IPEndPoint Mapped = IPEndPoint.Parse(@"203.0.113.5:40000");

	private static readonly TimeSpan ShortReceiveTimeout = TimeSpan.FromMilliseconds(500);

	[Test]
	public async Task Rfc3489QueryReportsEachStepAsync(CancellationToken cancellationToken)
	{
		ProgressRecorder<ClassicStunResult> progress = new();
		await using UdpStunServer server = UdpStunServer.Unresponsive(Interference.None);
		await using StunClient3489 client = new(server.EndPoint, Loopback) { ReceiveTimeout = ShortReceiveTimeout };

		ClassicStunResult result = await client.QueryAsync(progress, cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.NatType).IsEqualTo(NatType.UdpBlocked);
			await Assert.That(progress.Reports).IsEquivalentTo([new ClassicStunResult(), result], CollectionOrdering.Matching);
		}
	}

	[Test]
	public async Task Rfc5780UdpMappingTestReportsEachStepAsync(CancellationToken cancellationToken)
	{
		ProgressRecorder<StunResult5389> progress = new();
		await using UdpStunServer server = UdpStunServer.Responding(Mapped, Interference.None);
		await using StunClient5389UDP client = new(server.EndPoint, Loopback);

		StunResult5389 result = await client.MappingBehaviorTestAsync(progress, cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(progress.Reports).IsEquivalentTo([new StunResult5389(), result], CollectionOrdering.Matching);
		}
	}

	[Test]
	public async Task Rfc5780TcpQueryReportsTheFilteringBehaviorItSetsLastAsync(CancellationToken cancellationToken)
	{
		ProgressRecorder<StunResult5389> progress = new();
		// Without ConnectTimeout, only the refusal can end the connection attempt
		await using StunClient5389TCP client = new(GetClosedEndPoint(), Loopback) { ConnectTimeout = Timeout.InfiniteTimeSpan };

		StunResult5389 result = await client.QueryAsync(progress, cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Fail);
			await Assert.That(result.FilteringBehavior).IsEqualTo(FilteringBehavior.None);
			await Assert.That(progress.Reports).IsEquivalentTo([new StunResult5389(), result with { FilteringBehavior = FilteringBehavior.Unknown }, result], CollectionOrdering.Matching);
		}
	}

	private static IPEndPoint GetClosedEndPoint()
	{
		using TcpListener listener = new(IPAddress.Loopback, 0);
		listener.Start();
		return (IPEndPoint)listener.LocalEndpoint;
	}

	// Records synchronously, unlike Progress<T>, which posts to the captured context or the thread pool, so every report has arrived when the test ends
	private sealed class ProgressRecorder<T> : IProgress<T>
	{
		public List<T> Reports { get; } = [];

		public void Report(T value)
		{
			Reports.Add(value);
		}
	}
}
