using Microsoft.Extensions.Time.Testing;
using STUN.Server;
using TUnit.Assertions.Enums;

namespace STUN.Tests;

public sealed class StunClientProgressTest
{
	private static readonly IPEndPoint Loopback = new(IPAddress.Loopback, 0);

	private static readonly IPEndPoint Mapped = IPEndPoint.Parse("203.0.113.5:40000");

	[Test]
	public async Task Rfc3489QueryReportsEachStepAsync(CancellationToken cancellationToken)
	{
		ProgressRecorder<ClassicStunResult> progress = new();
		FakeTimeProvider time = new();
		using Socket server = UdpSockets.Bind(IPAddress.Loopback, 0);
		ObservingUdpProxy proxy = new(new NoneUdpProxy(Loopback));
		await using StunUdpClient client = new(proxy) { TimeProvider = time, ReceiveTimeout = TimeSpan.FromMilliseconds(500) };

		ValueTask<ClassicStunResult> query = client.RunAsync(new Stun3489NatTypeDiscovery(server.GetLocalEndPoint()), progress, cancellationToken);
		await UdpSockets.ReceiveRequestAsync(server, cancellationToken);
		await proxy.WaitForReceiveAsync(cancellationToken);
		time.Advance(client.ReceiveTimeout);
		ClassicStunResult result = await query;

		await Assert.That(result.NatType).IsEqualTo(NatType.UdpBlocked);
		await Assert.That(progress.Reports).IsEquivalentTo([new ClassicStunResult(), result], CollectionOrdering.Matching);
	}

	[Test]
	public async Task AuthenticationRetryDoesNotReportDuplicateMappingProgressAsync(CancellationToken cancellationToken)
	{
		ProgressRecorder<StunResult5389> progress = new();
		StunCredential.LongTerm account = new("alice", "secret", "example.org");
		await using UdpStunServer server = new(Mapped, new StunServer(account) { Fingerprint = true });
		await using StunUdpClient client = new(Loopback);

		StunResult5389 result = await client.QueryAsync(server.EndPoint, StunTest.Mapping, new() { Credential = account, Fingerprint = true }, progress, cancellationToken);

		await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
		await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
		await Assert.That(progress.Reports).IsEquivalentTo([new StunResult5389(), result], CollectionOrdering.Matching);
	}

	[Test]
	public async Task TcpQueryReportsFilteringNotApplicableWithTheResultAsync(CancellationToken cancellationToken)
	{
		ProgressRecorder<StunResult5389> progress = new();
		using TcpClient notListening = new(Loopback);
		await using StunTcpClient client = new(Loopback) { ConnectTimeout = Timeout.InfiniteTimeSpan };

		StunResult5389 result = await client.QueryAsync(notListening.Client.GetLocalEndPoint(), progress: progress, cancellationToken: cancellationToken);

		await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Fail);
		await Assert.That(result.FilteringBehavior).IsEqualTo(FilteringBehavior.None);
		await Assert.That(progress.Reports).IsEquivalentTo([new StunResult5389(), result], CollectionOrdering.Matching);
	}

	// Progress<T> would post asynchronously and could still have pending reports at assertion time.
	private sealed class ProgressRecorder<T> : IProgress<T>
	{
		public List<T> Reports { get; } = [];

		public void Report(T value)
		{
			Reports.Add(value);
		}
	}
}
