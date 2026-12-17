namespace NatTypeTester.Application.Settings;

internal static class SettingsMapper
{
	extension(AppConfig config)
	{
		public AppSettingsDto ToSettingsDto()
		{
			return new AppSettingsDto
			{
				Language = config.Language,
				IsAddressHidden = config.IsAddressHidden,
				ProxyType = config.ProxyType,
				ProxyServer = config.ProxyServer,
				ProxyUser = config.ProxyUser,
				ProxyPassword = config.ProxyPassword,
				SkipCertificateValidation = config.SkipCertificateValidation,
				CurrentStunServer = config.CurrentStunServer,
				StunServers = config.StunServers,
				StunServerListUri = config.StunServerListUri,
				AutoCheckUpdate = config.AutoCheckUpdate,
				CheckUpdateInterval = config.CheckUpdateInterval,
				IncludePreRelease = config.IncludePreRelease
			};
		}

		// 编译器只检查 ToSettingsDto 有没有漏掉属性，这个方向由往返测试检查
		public AppConfig With(AppSettingsDto settings)
		{
			return config with
			{
				Language = settings.Language,
				IsAddressHidden = settings.IsAddressHidden,
				ProxyType = settings.ProxyType,
				ProxyServer = settings.ProxyServer,
				ProxyUser = settings.ProxyUser,
				ProxyPassword = settings.ProxyPassword,
				SkipCertificateValidation = settings.SkipCertificateValidation,
				CurrentStunServer = settings.CurrentStunServer,
				StunServers = settings.StunServers,
				StunServerListUri = settings.StunServerListUri,
				AutoCheckUpdate = settings.AutoCheckUpdate,
				CheckUpdateInterval = settings.CheckUpdateInterval,
				IncludePreRelease = settings.IncludePreRelease
			};
		}
	}
}
