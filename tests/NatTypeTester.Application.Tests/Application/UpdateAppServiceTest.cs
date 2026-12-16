namespace NatTypeTester.Application.Tests.Application;

public sealed class UpdateAppServiceTest
{
	private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

	private static readonly UpdateCheckInput Input = new() { Proxy = new ProxyOptions { Type = ProxyType.Plain } };

	private readonly IUpdateCheckerMock _checker = IUpdateChecker.Mock();
	private readonly FakeTimeProvider _time = new(Now);

	[Test]
	[Arguments(false, 2.0)]
	[Arguments(true, 0.5)]
	public async Task CheckIsSkippedWhenDisabledOrNotDueAsync(bool autoCheckUpdate, double hoursSinceLastCheck, CancellationToken cancellationToken)
	{
		FakeConfigManager config = new(new AppConfig { AutoCheckUpdate = autoCheckUpdate, CheckUpdateInterval = TimeSpan.FromHours(1), LastUpdateCheckTime = Now - TimeSpan.FromHours(hoursSinceLastCheck) });

		UpdateCheckResult? result = await Create(config).CheckIfDueAsync(Input, cancellationToken);

		await Assert.That(result).IsNull();
		_checker.CheckAsync(AnyArgs()).WasNeverCalled();
	}

	[Test]
	public async Task DueCheckRecordsTheCheckTimeAsync(CancellationToken cancellationToken)
	{
		FakeConfigManager config = new(new AppConfig { CheckUpdateInterval = TimeSpan.FromHours(1), LastUpdateCheckTime = Now - TimeSpan.FromHours(2) });
		_checker.CheckAsync(AnyArgs()).Returns(new UpdateCheck(true, "99.0.0"));

		UpdateCheckResult? result = await Create(config).CheckIfDueAsync(Input, cancellationToken);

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
		_checker.CheckAsync(AnyArgs()).Throws(new HttpRequestException());

		UpdateCheckResult? result = await Create(config).CheckIfDueAsync(Input, cancellationToken);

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
		_checker.CheckAsync(AnyArgs()).Throws(new HttpRequestException());
		UpdateAppService service = Create(new FakeConfigManager(new AppConfig { CheckUpdateInterval = TimeSpan.FromHours(1) }));

		await service.CheckIfDueAsync(Input, cancellationToken);
		_time.Advance(TimeSpan.FromMinutes(59));
		await service.CheckIfDueAsync(Input, cancellationToken);
		_checker.CheckAsync(AnyArgs()).WasCalled(Times.Once);
		_time.Advance(TimeSpan.FromMinutes(1));
		await service.CheckIfDueAsync(Input, cancellationToken);

		_checker.CheckAsync(AnyArgs()).WasCalled(Times.Exactly(2));
	}

	[Test]
	public async Task DueCheckIsStillCancellableAsync()
	{
		CancellationToken cancelled = new(canceled: true);
		_checker.CheckAsync(AnyArgs()).Throws(new OperationCanceledException(cancelled));

		await Assert.ThrowsAsync<OperationCanceledException>(() => Create(new FakeConfigManager()).CheckIfDueAsync(Input, cancelled));
	}

	private UpdateAppService Create(FakeConfigManager config)
	{
		return new UpdateAppService(_checker, config, _time);
	}
}
