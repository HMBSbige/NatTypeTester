namespace NatTypeTester.Application.Tests.Fakes;

// 和真实的管理器一样每次更新换上新的快照：拿着旧快照的地方读不到之后的修改，测试才能发现
internal sealed class FakeConfigManager(AppConfig? config = null) : IAppConfigWriter
{
	private readonly Lock _lock = new();
	private volatile AppConfig _config = (config ?? new AppConfig()).Normalize();

	public AppConfig Config => _config;

	public ValueTask<AppConfig> GetAsync(CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_config);
	}

	public ValueTask UpdateAsync(Func<AppConfig, AppConfig> update, CancellationToken cancellationToken = default)
	{
		lock (_lock)
		{
			_config = update(_config).Normalize();
		}

		return ValueTask.CompletedTask;
	}
}
