namespace NatTypeTester.Infrastructure.Stun;

internal sealed class StunNatBehaviorTester : INatBehaviorTester
{
	public Task<NatBehaviorResult> BindingTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		return RunAsync(request, transport, StunTest.Binding, progress, cancellationToken);
	}

	public Task<NatBehaviorResult> MappingBehaviorTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		return RunAsync(request, transport, StunTest.Mapping, progress, cancellationToken);
	}

	public Task<NatBehaviorResult> FilteringBehaviorTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		if (!transport.SupportsFilteringTest)
		{
			return Task.FromException<NatBehaviorResult>(new ArgumentOutOfRangeException(nameof(transport), transport, null));
		}

		return RunAsync(request, transport, StunTest.Filtering, progress, cancellationToken);
	}

	public Task<NatBehaviorResult> QueryAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		return RunAsync(request, transport, StunTest.Query, progress, cancellationToken);
	}

	private static async Task<NatBehaviorResult> RunAsync(StunTestRequest request, TransportType transport, StunTest test, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		StunEndpointResolver.ResolvedEndpoints endpoints = await StunEndpointResolver.ResolveAsync(request, cancellationToken);
		await using StunClient client = endpoints.CreateClient(request, transport);
		StunResult5389 result = await client.QueryAsync(endpoints.Server, test, progress: progress.ToStunProgress(), cancellationToken: cancellationToken);
		return result.ToNatBehaviorResult();
	}
}
