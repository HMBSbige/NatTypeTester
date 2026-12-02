using System.Collections;

namespace NatTypeTester.Application.Tests.Application;

public sealed class SettingsMapperTest
{
	[Test]
	public async Task EverySettingSurvivesTheRoundTripAsync()
	{
		AppConfig config = new()
		{
			Language = "zh-Hans",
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
			await Assert.That(PropertiesLeftAtDefault(config)).IsEmpty();
			await Assert.That(restored).IsEqualTo(config);
		}
	}

	// 新增配置项时这里也要设上非默认值，否则漏掉的映射测不出来
	private static string[] PropertiesLeftAtDefault(AppConfig config)
	{
		AppConfig defaults = new AppConfig().Normalize();
		return [.. typeof(AppConfig).GetProperties().Where(property => IsSame(property.GetValue(config), property.GetValue(defaults))).Select(static property => property.Name)];

		static bool IsSame(object? x, object? y)
		{
			return x is IEnumerable first && y is IEnumerable second ? first.Cast<object>().SequenceEqual(second.Cast<object>()) : Equals(x, y);
		}
	}
}
