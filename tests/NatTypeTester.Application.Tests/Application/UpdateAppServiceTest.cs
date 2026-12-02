namespace NatTypeTester.Application.Tests.Application;

public sealed class UpdateAppServiceTest
{
	private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

	private static readonly UpdateCheck NewVersion = new(true, "99.0.0");

	private static readonly UpdateCheckInput Input = new() { Proxy = new ProxyOptions { Type = ProxyType.Plain } };

	[Test]
	[Arguments(false, 2.0)]
	[Arguments(true, 0.5)]
	public async Task CheckIsSkippedWhenDisabledOrNotDueAsync(bool autoCheckUpdate, double hoursSinceLastCheck, CancellationToken cancellationToken)
	{
		FakeConfigManager config = new(new AppConfig { AutoCheckUpdate = autoCheckUpdate, CheckUpdateInterval = TimeSpan.FromHours(1), LastUpdateCheckTime = Now - TimeSpan.FromHours(hoursSinceLastCheck) });
		FakeUpdateChecker checker = new(static () => NewVersion);

		UpdateCheckResult? result = await Create(checker, config).CheckIfDueAsync(Input, cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result).IsNull();
			await Assert.That(checker.CallCount).IsEqualTo(0);
		}
	}

	[Test]
	public async Task DueCheckRecordsTheCheckTimeAsync(CancellationToken cancellationToken)
	{
		FakeConfigManager config = new(new AppConfig { CheckUpdateInterval = TimeSpan.FromHours(1), LastUpdateCheckTime = Now - TimeSpan.FromHours(2) });

		UpdateCheckResult? result = await Create(new FakeUpdateChecker(static () => NewVersion), config).CheckIfDueAsync(Input, cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result).IsEqualTo(new UpdateCheckResult(true, "99.0.0"));
			await Assert.That(config.Config.LastUpdateCheckTime).IsEqualTo(Now);
		}
	}

	// 记下时间会把下次检查推迟一个间隔，失败的检查不能算数
	[Test]
	public async Task FailedDueCheckReturnsNullWithoutRecordingTheCheckTimeAsync(CancellationToken cancellationToken)
	{
		FakeConfigManager config = new();

		UpdateCheckResult? result = await Create(new FakeUpdateChecker(static () => throw new HttpRequestException("No network.")), config).CheckIfDueAsync(Input, cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result).IsNull();
			await Assert.That(config.Config.LastUpdateCheckTime).IsNull();
		}
	}

	// 失败不记检查时间，但也不能让每分钟一次的轮询每次都去请求
	[Test]
	public async Task FailedDueCheckIsRetriedOnlyAfterAnIntervalAsync(CancellationToken cancellationToken)
	{
		FakeTimeProvider timeProvider = new(Now);
		FakeUpdateChecker checker = new(static () => throw new HttpRequestException("No network."));
		UpdateAppService service = new(checker, new FakeConfigManager(new AppConfig { CheckUpdateInterval = TimeSpan.FromHours(1) }), timeProvider);

		await service.CheckIfDueAsync(Input, cancellationToken);
		timeProvider.Advance(TimeSpan.FromMinutes(59));
		await service.CheckIfDueAsync(Input, cancellationToken);
		int callsWithinInterval = checker.CallCount;
		timeProvider.Advance(TimeSpan.FromMinutes(1));
		await service.CheckIfDueAsync(Input, cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(callsWithinInterval).IsEqualTo(1);
			await Assert.That(checker.CallCount).IsEqualTo(2);
		}
	}

	[Test]
	public async Task DueCheckIsStillCancellableAsync()
	{
		using CancellationTokenSource cancelled = new();
		await cancelled.CancelAsync();

		await Assert.ThrowsAsync<OperationCanceledException>(() => Create(new FakeUpdateChecker(static () => NewVersion), new FakeConfigManager()).CheckIfDueAsync(Input, cancelled.Token));
	}

	private static UpdateAppService Create(FakeUpdateChecker checker, FakeConfigManager config)
	{
		return new UpdateAppService(checker, config, new FakeTimeProvider(Now));
	}
}
