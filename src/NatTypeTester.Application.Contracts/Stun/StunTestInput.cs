namespace NatTypeTester.Application.Contracts.Stun;

public sealed record StunTestInput
{
	public required string StunServer { get; init; }

	public required ProxyOptions Proxy { get; init; }

	public string? LocalEndPoint { get; init; }

	public bool SkipCertificateValidation { get; init; }
}
