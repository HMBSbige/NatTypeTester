namespace NatTypeTester.Infrastructure.Stun;

internal sealed class StunClassicNatTester : IClassicNatTester
{
	public async Task<ClassicNatResult> TestAsync(StunTestRequest request, IProgress<ClassicNatResult>? progress, CancellationToken cancellationToken)
	{
		StunEndpointResolver.ResolvedEndpoints endpoints = await StunEndpointResolver.ResolveAsync(request, cancellationToken);

		await using StunClient client = endpoints.CreateClient(request, TransportType.Udp);
		return (await client.RunAsync(new Stun3489NatTypeDiscovery(endpoints.Server), progress.ToStunProgress(), cancellationToken)).ToClassicNatResult();
	}
}
