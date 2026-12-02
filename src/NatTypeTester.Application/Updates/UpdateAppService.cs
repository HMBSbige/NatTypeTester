namespace NatTypeTester.Application.Updates;

internal sealed class UpdateAppService(IUpdateChecker updateChecker, IAppConfigWriter configWriter, TimeProvider timeProvider) : IUpdateAppService
{
	// LastUpdateCheckTime 只记成功的检查；失败后也要等满一个间隔再试，否则每分钟一次的轮询会持续请求 GitHub
	private DateTimeOffset? _lastAutoCheckAttempt;

	public string CurrentVersion { get; } = NuGetVersion.TryParse(ThisAssembly.Info.InformationalVersion, out NuGetVersion? version) ? version.ToNormalizedString() : string.Empty;

	public async Task<UpdateCheckResult> CheckForUpdateAsync(UpdateCheckInput input, CancellationToken cancellationToken = default)
	{
		UpdateCheck check = await updateChecker.CheckAsync(CurrentVersion, input.IncludePreRelease, InputParser.ToProxySettings(input.Proxy), cancellationToken);

		DateTimeOffset checkTime = timeProvider.GetLocalNow();
		await configWriter.UpdateAsync(config => config with { LastUpdateCheckTime = checkTime }, cancellationToken);

		return new UpdateCheckResult(check.HasUpdate, check.LatestVersion);
	}

	public async Task<UpdateCheckResult?> CheckIfDueAsync(UpdateCheckInput input, CancellationToken cancellationToken = default)
	{
		AppConfig config = await configWriter.GetAsync(cancellationToken);
		DateTimeOffset now = timeProvider.GetLocalNow();

		if (!config.AutoCheckUpdate || now - config.LastUpdateCheckTime < config.CheckUpdateInterval || now - _lastAutoCheckAttempt < config.CheckUpdateInterval)
		{
			return null;
		}

		_lastAutoCheckAttempt = now;

		try
		{
			return await CheckForUpdateAsync(input, cancellationToken);
		}
		catch (Exception) when (!cancellationToken.IsCancellationRequested)
		{
			return null;
		}
	}
}
