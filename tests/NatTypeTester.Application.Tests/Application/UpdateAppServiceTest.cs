namespace NatTypeTester.Application.Tests.Application;

public sealed class UpdateAppServiceTest
{
	private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

	private static readonly UpdateCheckInput Input = new() { Proxy = new ProxyOptions { Type = ProxyType.Plain } };

	[Test]
	[Arguments(false, 2.0)]
	[Arguments(true, 0.5)]
	public async Task CheckIsSkippedWhenDisabledOrNotDueAsync(bool autoCheckUpdate, double hoursSinceLastCheck, CancellationToken cancellationToken)
	{
		FakeConfigManager config = new(new AppConfig { AutoCheckUpdate = autoCheckUpdate, CheckUpdateInterval = TimeSpan.FromHours(1), LastUpdateCheckTime = Now - TimeSpan.FromHours(hoursSinceLastCheck) });
		Mock<IUpdateChecker> checker = IUpdateChecker.Mock();

		UpdateCheckResult? result = await Create(checker.Object, config).CheckIfDueAsync(Input, cancellationToken);

		await Assert.That(result).IsNull();
		checker.CheckAsync(AnyArgs()).WasNeverCalled();
	}

	[Test]
	public async Task DueCheckRecordsTheCheckTimeAsync(CancellationToken cancellationToken)
	{
		FakeConfigManager config = new(new AppConfig { CheckUpdateInterval = TimeSpan.FromHours(1), LastUpdateCheckTime = Now - TimeSpan.FromHours(2) });
		Mock<IUpdateChecker> checker = IUpdateChecker.Mock();
		checker.CheckAsync(AnyArgs()).Returns(new UpdateCheck(true, "99.0.0"));

		UpdateCheckResult? result = await Create(checker.Object, config).CheckIfDueAsync(Input, cancellationToken);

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

		UpdateCheckResult? result = await Create(OfflineChecker().Object, config).CheckIfDueAsync(Input, cancellationToken);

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
		Mock<IUpdateChecker> checker = OfflineChecker();
		UpdateAppService service = new(checker.Object, new FakeConfigManager(new AppConfig { CheckUpdateInterval = TimeSpan.FromHours(1) }), timeProvider);

		await service.CheckIfDueAsync(Input, cancellationToken);
		timeProvider.Advance(TimeSpan.FromMinutes(59));
		await service.CheckIfDueAsync(Input, cancellationToken);
		checker.CheckAsync(AnyArgs()).WasCalled(Times.Once);
		timeProvider.Advance(TimeSpan.FromMinutes(1));
		await service.CheckIfDueAsync(Input, cancellationToken);

		checker.CheckAsync(AnyArgs()).WasCalled(Times.Exactly(2));
	}

	[Test]
	public async Task DueCheckIsStillCancellableAsync()
	{
		using CancellationTokenSource cancelled = new();
		await cancelled.CancelAsync();
		Mock<IUpdateChecker> checker = IUpdateChecker.Mock();
		checker.CheckAsync(AnyArgs()).Throws(new OperationCanceledException(cancelled.Token));

		await Assert.ThrowsAsync<OperationCanceledException>(() => Create(checker.Object, new FakeConfigManager()).CheckIfDueAsync(Input, cancelled.Token));
	}

	private static Mock<IUpdateChecker> OfflineChecker()
	{
		Mock<IUpdateChecker> checker = IUpdateChecker.Mock();
		checker.CheckAsync(AnyArgs()).Throws(new HttpRequestException("No network."));
		return checker;
	}

	private static UpdateAppService Create(IUpdateChecker checker, FakeConfigManager config)
	{
		return new UpdateAppService(checker, config, new FakeTimeProvider(Now));
	}
}
