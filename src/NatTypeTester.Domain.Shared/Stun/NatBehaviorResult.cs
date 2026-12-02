namespace NatTypeTester.Domain.Shared.Stun;

public sealed record NatBehaviorResult
{
	public BindingTestResult BindingTestResult { get; init; }

	public MappingBehavior MappingBehavior { get; init; }

	public FilteringBehavior FilteringBehavior { get; init; }

	public IPEndPoint? PublicEndPoint { get; init; }

	public IPEndPoint? LocalEndPoint { get; init; }
}
