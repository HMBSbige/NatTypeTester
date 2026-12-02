namespace NatTypeTester.Application.Stun;

internal sealed class Rfc5780AppService(INatBehaviorTester tester) : IRfc5780AppService
{
	public async Task<NatBehaviorResult> TestAsync(StunTestInput input, TransportType transport, StunTestType testType, IProgress<NatBehaviorResult>? progress = null, CancellationToken cancellationToken = default)
	{
		StunTestRequest request = InputParser.ParseStunTest(input, transport is TransportType.Tls or TransportType.Dtls ? StunConsts.DefaultTlsPort : StunConsts.DefaultPort);

		if (testType is StunTestType.Filtering && !transport.SupportsFilteringTest)
		{
			throw new UserFriendlyException(new InputFailure.FilteringRequiresUdp());
		}

		return await (testType switch
		{
			StunTestType.Combining when !transport.SupportsFilteringTest => tester.MappingBehaviorTestAsync(request, transport, progress, cancellationToken),
			StunTestType.Combining => tester.QueryAsync(request, transport, progress, cancellationToken),
			StunTestType.Binding => tester.BindingTestAsync(request, transport, progress, cancellationToken),
			StunTestType.Mapping => tester.MappingBehaviorTestAsync(request, transport, progress, cancellationToken),
			StunTestType.Filtering => tester.FilteringBehaviorTestAsync(request, transport, progress, cancellationToken)
		});
	}
}
