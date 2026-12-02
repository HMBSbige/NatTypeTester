namespace NatTypeTester.Application.Contracts.Network;

public sealed record ProxyOptions
{
	public required ProxyType Type { get; init; }

	public string? Server { get; init; }

	public string? UserName { get; init; }

	public string? Password { get; init; }
}
