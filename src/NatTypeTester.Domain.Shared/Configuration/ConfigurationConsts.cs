namespace NatTypeTester.Domain.Shared.Configuration;

public static class ConfigurationConsts
{
	private const string ConfigFileName = "config.json";

	public const bool DefaultIsAddressHidden = true;

	public const bool DefaultAutoCheckUpdate = true;

	public static readonly TimeSpan DefaultCheckUpdateInterval = TimeSpan.FromHours(24);

	// 不加 DoNotVerify 时，Linux 上还没有 ~/.config 会返回空串，配置会写到当前目录
	public static string ConfigDirectory { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), AppConsts.Name);

	public static string ConfigFilePath { get; } = Path.Combine(ConfigDirectory, ConfigFileName);

	public static readonly ImmutableArray<string> DefaultStunServers =
	[
		"stun.fitauto.ru",
		"stun.m-online.net",
		"stun.mixvoip.com",
		"stun.voipgate.com",
		"stun.t-online.de",
		"stun.srce.hr",
		"stun.aa.net.uk",
		"stun.miwifi.com"
	];
}
