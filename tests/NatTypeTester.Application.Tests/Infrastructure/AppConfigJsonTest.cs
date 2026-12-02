namespace NatTypeTester.Application.Tests.Infrastructure;

// 配置文件里的属性名和取值格式一改，已有的配置就读不回来
public sealed class AppConfigJsonTest : IDisposable
{
	private readonly TestDirectory _directory = new();

	public void Dispose()
	{
		_directory.Dispose();
	}

	[Test]
	public async Task ExistingConfigIsReadCompletelyAsync(CancellationToken cancellationToken)
	{
		string path = _directory.Combine("config.json");
		await File.WriteAllTextAsync
		(
			path,
			"""
			{
				"Language": "zh-Hans",
				"ProxyType": 1,
				"ProxyServer": "127.0.0.1:1080",
				"ProxyUser": "user",
				"ProxyPassword": "password",
				"CurrentStunServer": "stun.example.com:3478",
				"StunServers": ["stun.example.com:3478", "stun.example.net"],
				"StunServerListUri": "https://example.com/stun.txt",
				"AutoCheckUpdate": false,
				"CheckUpdateInterval": "02:30:00",
				"IncludePreRelease": true,
				"LastUpdateCheckTime": "2026-01-02T03:04:05+08:00",
				"SkipCertificateValidation": true
			}
			""",
			cancellationToken
		);

		using AppConfigManager manager = new(Options.Create(new AppConfigStorageOptions { FilePath = path }), TimeProvider.System);
		AppConfig config = await manager.GetAsync(cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(config).IsEqualTo
			(
				new AppConfig
				{
					Language = "zh-Hans",
					ProxyType = ProxyType.Socks5,
					ProxyServer = "127.0.0.1:1080",
					ProxyUser = "user",
					ProxyPassword = "password",
					CurrentStunServer = "stun.example.com:3478",
					StunServers = config.StunServers,
					StunServerListUri = "https://example.com/stun.txt",
					AutoCheckUpdate = false,
					CheckUpdateInterval = new TimeSpan(2, 30, 0),
					IncludePreRelease = true,
					LastUpdateCheckTime = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(8)),
					SkipCertificateValidation = true
				}
			);
			await Assert.That(config.StunServers).IsEquivalentTo((string[])["stun.example.com:3478", "stun.example.net"], CollectionOrdering.Matching);
		}
	}
}
