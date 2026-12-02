namespace NatTypeTester.ViewModels.Settings;

public sealed partial class ConnectionSettingsViewModel(ISettingsAppService settingsAppService) : ViewModelBase
{
	[Reactive]
	public partial ProxyType ProxyType { get; set; }

	[Reactive]
	public partial string? ProxyServer { get; set; }

	[Reactive]
	public partial string? ProxyUser { get; set; }

	[Reactive]
	public partial string? ProxyPassword { get; set; }

	[Reactive]
	public partial bool SkipCertificateValidation { get; set; }

	internal void ApplySettings(AppSettingsDto settings)
	{
		ProxyType = settings.ProxyType;
		ProxyServer = settings.ProxyServer;
		ProxyUser = settings.ProxyUser;
		ProxyPassword = settings.ProxyPassword;
		SkipCertificateValidation = settings.SkipCertificateValidation;

		PersistSetting(settingsAppService, this.WhenChanged(static viewModel => viewModel.ProxyType), static (current, value) => current with { ProxyType = value });
		PersistSetting(settingsAppService, this.WhenChanged(static viewModel => viewModel.ProxyServer), static (current, value) => current with { ProxyServer = value });
		PersistSetting(settingsAppService, this.WhenChanged(static viewModel => viewModel.ProxyUser), static (current, value) => current with { ProxyUser = value });
		PersistSetting(settingsAppService, this.WhenChanged(static viewModel => viewModel.ProxyPassword), static (current, value) => current with { ProxyPassword = value });
		PersistSetting(settingsAppService, this.WhenChanged(static viewModel => viewModel.SkipCertificateValidation), static (current, value) => current with { SkipCertificateValidation = value });
	}

	internal ProxyOptions CreateProxyOptions()
	{
		return new ProxyOptions
		{
			Type = ProxyType,
			Server = ProxyServer,
			UserName = ProxyUser,
			Password = ProxyPassword
		};
	}

	internal StunTestInput CreateStunTestInput(string stunServer, string? localEndPoint)
	{
		return new StunTestInput
		{
			StunServer = stunServer,
			Proxy = CreateProxyOptions(),
			LocalEndPoint = localEndPoint,
			SkipCertificateValidation = SkipCertificateValidation
		};
	}
}
