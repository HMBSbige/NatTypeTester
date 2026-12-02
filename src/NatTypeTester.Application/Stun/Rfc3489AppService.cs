namespace NatTypeTester.Application.Stun;

internal sealed class Rfc3489AppService(IClassicNatTester tester) : IRfc3489AppService
{
	public async Task<ClassicNatResult> TestAsync(StunTestInput input, IProgress<ClassicNatResult>? progress = null, CancellationToken cancellationToken = default)
	{
		StunTestRequest request = InputParser.ParseStunTest(input, StunConsts.DefaultPort);

		return await tester.TestAsync(request, progress, cancellationToken);
	}
}
