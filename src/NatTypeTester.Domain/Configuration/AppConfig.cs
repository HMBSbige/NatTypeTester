namespace NatTypeTester.Domain.Configuration;

// 配置管理器发布的快照由读取方不加锁地共用，所以不可变，规范化也返回新实例
public sealed record AppConfig
{
	public string? Language { get; init; }

	public bool IsAddressHidden { get; init; } = ConfigurationConsts.DefaultIsAddressHidden;

	public ProxyType ProxyType { get; init; }

	public string? ProxyServer { get; init; }

	public string? ProxyUser { get; init; }

	public string? ProxyPassword { get; init; }

	public string? CurrentStunServer { get; init; }

	public IReadOnlyList<string> StunServers { get; init; } = [];

	public string? StunServerListUri { get; init; }

	public bool AutoCheckUpdate { get; init; } = ConfigurationConsts.DefaultAutoCheckUpdate;

	public TimeSpan CheckUpdateInterval { get; init; } = ConfigurationConsts.DefaultCheckUpdateInterval;

	public bool IncludePreRelease { get; init; }

	public DateTimeOffset? LastUpdateCheckTime { get; init; }

	public bool SkipCertificateValidation { get; init; }

	public AppConfig Normalize()
	{
		// 手改的配置里 StunServers 可能是 null
		return StunServers is { Count: > 0 } ? this : this with { StunServers = ConfigurationConsts.DefaultStunServers };
	}
}
