namespace NatTypeTester.Application.Contracts.Stun;

public sealed record LoadStunServerListInput
{
	public required string Uri { get; init; }

	public required ProxyOptions Proxy { get; init; }
}
