using System.Reflection;

namespace NatTypeTester.Application.Tests.Application;

public sealed class SettingsMapperTest
{
	[Test]
	public async Task EverySettingSurvivesTheRoundTripAsync()
	{
		AppConfig config = new()
		{
			Language = "zh-Hans",
			IsAddressHidden = false,
			ProxyType = ProxyType.Socks5,
			ProxyServer = "127.0.0.1:1080",
			ProxyUser = "user",
			ProxyPassword = "password",
			CurrentStunServer = "stun.example.com",
			StunServers = ["stun.example.com"],
			StunServerListUri = "https://example.com/stun.txt",
			AutoCheckUpdate = false,
			CheckUpdateInterval = TimeSpan.FromHours(2),
			IncludePreRelease = true,
			LastUpdateCheckTime = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
			SkipCertificateValidation = true
		};

		// 上次检查更新的时间不是设置，由基础配置带过来
		AppConfig restored = new AppConfig { LastUpdateCheckTime = config.LastUpdateCheckTime }.With(config.ToSettingsDto());

		using (Assert.Multiple())
		{
			// 每个配置项都要设成非默认值，否则漏掉的映射测不出来
			AppConfig defaults = new AppConfig().Normalize();
			foreach (PropertyInfo property in typeof(AppConfig).GetProperties())
			{
				await Assert.That(property.GetValue(config)).IsNotEquivalentTo(property.GetValue(defaults)).Because(property.Name);
			}

			await Assert.That(restored).IsEquivalentTo(config);
		}
	}
}
