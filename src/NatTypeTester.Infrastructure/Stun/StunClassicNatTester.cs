namespace NatTypeTester.Infrastructure.Stun;

internal sealed class StunClassicNatTester : IClassicNatTester
{
	public async Task<ClassicNatResult> TestAsync(StunTestRequest request, IProgress<ClassicNatResult>? progress, CancellationToken cancellationToken)
	{
		StunEndpointResolver.ResolvedEndpoints endpoints = await StunEndpointResolver.ResolveAsync(request, cancellationToken);

		await using IUdpProxy proxy = endpoints.CreateUdpProxy(request, dtls: false);
		await using StunClient3489 client = new(endpoints.Server, proxy);

		return (await client.QueryAsync(progress.ToStunProgress(), cancellationToken)).ToClassicNatResult();
	}
}
