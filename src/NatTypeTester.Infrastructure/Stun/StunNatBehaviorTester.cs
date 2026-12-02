namespace NatTypeTester.Infrastructure.Stun;

internal sealed class StunNatBehaviorTester : INatBehaviorTester
{
	public Task<NatBehaviorResult> BindingTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		return RunAsync(request, transport, progress, static (client, progress, cancellationToken) => client.BindingTestAsync(progress, cancellationToken), cancellationToken);
	}

	public Task<NatBehaviorResult> MappingBehaviorTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		return RunAsync(request, transport, progress, static (client, progress, cancellationToken) => client.MappingBehaviorTestAsync(progress, cancellationToken), cancellationToken);
	}

	public Task<NatBehaviorResult> FilteringBehaviorTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		if (!transport.SupportsFilteringTest)
		{
			return Task.FromException<NatBehaviorResult>(new ArgumentOutOfRangeException(nameof(transport), transport, null));
		}

		return RunUdpAsync(request, transport, progress, static (client, progress, cancellationToken) => client.FilteringBehaviorTestAsync(progress, cancellationToken), cancellationToken);
	}

	public Task<NatBehaviorResult> QueryAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		return RunAsync(request, transport, progress, static (client, progress, cancellationToken) => client.QueryAsync(progress, cancellationToken), cancellationToken);
	}

	private static Task<NatBehaviorResult> RunAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, Func<IStunClient5389, IProgress<StunResult5389>?, CancellationToken, ValueTask<StunResult5389>> test, CancellationToken cancellationToken)
	{
		return transport switch
		{
			TransportType.Udp or TransportType.Dtls => RunUdpAsync(request, transport, progress, test, cancellationToken),
			TransportType.Tcp or TransportType.Tls => RunTcpAsync(request, transport, progress, test, cancellationToken)
		};
	}

	private static async Task<NatBehaviorResult> RunUdpAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, Func<StunClient5389UDP, IProgress<StunResult5389>?, CancellationToken, ValueTask<StunResult5389>> test, CancellationToken cancellationToken)
	{
		StunEndpointResolver.ResolvedEndpoints endpoints = await StunEndpointResolver.ResolveAsync(request, cancellationToken);

		await using IUdpProxy proxy = endpoints.CreateUdpProxy(request, transport is TransportType.Dtls);
		await using StunClient5389UDP client = new(endpoints.Server, proxy);

		return (await test(client, progress.ToStunProgress(), cancellationToken)).ToNatBehaviorResult();
	}

	private static async Task<NatBehaviorResult> RunTcpAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, Func<StunClient5389TCP, IProgress<StunResult5389>?, CancellationToken, ValueTask<StunResult5389>> test, CancellationToken cancellationToken)
	{
		StunEndpointResolver.ResolvedEndpoints endpoints = await StunEndpointResolver.ResolveAsync(request, cancellationToken);

		using ITcpProxy proxy = endpoints.CreateTcpProxy(request, transport is TransportType.Tls);
		await using StunClient5389TCP client = new(endpoints.Server, endpoints.Local, proxy);

		return (await test(client, progress.ToStunProgress(), cancellationToken)).ToNatBehaviorResult();
	}
}
