using NatTypeTester.Application.Contracts.Settings;
using NatTypeTester.Domain.Shared.Configuration;
using NatTypeTester.Domain.Shared.Network;
using NatTypeTester.ViewModels.Settings;
using NatTypeTester.ViewModels.Stun;

namespace NatTypeTester.Views.DesignViewModels;

// 预览器同样经过 UseNatTypeTesterApp 注册服务，直接取容器里的视图模型，用默认设置初始化，避免预览时读取用户的配置
internal static class DesignData
{
	public static MainWindowViewModel Main { get; } = CreateMain();

	public static RFC5780ViewModel RFC5780 => Main.RFC5780;

	public static SettingsViewModel Settings => Main.Settings;

	public static StunServerSettingsViewModel StunServer => Main.Settings.StunServer;

	private static MainWindowViewModel CreateMain()
	{
		MainWindowViewModel main = AppLocator.Current.GetRequiredService<MainWindowViewModel>();
		main.Settings.ApplySettings
		(
			new AppSettingsDto
			{
				Language = null,
				IsAddressHidden = ConfigurationConsts.DefaultIsAddressHidden,
				ProxyType = ProxyType.Plain,
				ProxyServer = null,
				ProxyUser = null,
				ProxyPassword = null,
				SkipCertificateValidation = false,
				CurrentStunServer = null,
				StunServers = ConfigurationConsts.DefaultStunServers,
				StunServerListUri = null,
				AutoCheckUpdate = ConfigurationConsts.DefaultAutoCheckUpdate,
				CheckUpdateInterval = ConfigurationConsts.DefaultCheckUpdateInterval,
				IncludePreRelease = false
			}
		);
		return main;
	}
}
