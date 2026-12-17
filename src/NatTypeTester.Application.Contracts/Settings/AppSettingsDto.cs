namespace NatTypeTester.Application.Contracts.Settings;

public sealed record AppSettingsDto
{
	public required string? Language { get; init; }

	public required bool IsAddressHidden { get; init; }

	public required ProxyType ProxyType { get; init; }

	public required string? ProxyServer { get; init; }

	public required string? ProxyUser { get; init; }

	public required string? ProxyPassword { get; init; }

	public required bool SkipCertificateValidation { get; init; }

	public required string? CurrentStunServer { get; init; }

	public required IReadOnlyList<string> StunServers { get; init; }

	public required string? StunServerListUri { get; init; }

	public required bool AutoCheckUpdate { get; init; }

	public required TimeSpan CheckUpdateInterval { get; init; }

	public required bool IncludePreRelease { get; init; }
}
