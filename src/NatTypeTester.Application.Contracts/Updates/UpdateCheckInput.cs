namespace NatTypeTester.Application.Contracts.Updates;

public sealed record UpdateCheckInput
{
	public bool IncludePreRelease { get; init; }

	public required ProxyOptions Proxy { get; init; }
}
