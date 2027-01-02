namespace NatTypeTester.ViewModels.Settings;

public sealed partial class UpdateSettingsViewModel : ViewModelBase
{
	// 是否到期由应用层按设置的间隔判断，设置里的最小间隔是 0.1 小时，每分钟问一次足以兑现
	internal static readonly TimeSpan AutoCheckPollInterval = TimeSpan.FromMinutes(1);

	private readonly ISettingsAppService _settingsAppService;
	private readonly ConnectionSettingsViewModel _connection;
	private readonly IUpdateAppService _updateAppService;
	private readonly INotificationService _notifications;
	private readonly ILauncherService _launcher;
	private readonly TimeProvider _timeProvider;
	private string? _notifiedVersion;

	public UpdateSettingsViewModel(ISettingsAppService settingsAppService, ConnectionSettingsViewModel connection, IUpdateAppService updateAppService, INotificationService notifications, ILauncherService launcher, TimeProvider timeProvider)
	{
		_settingsAppService = settingsAppService;
		_connection = connection;
		_updateAppService = updateAppService;
		_notifications = notifications;
		_launcher = launcher;
		_timeProvider = timeProvider;

		CheckUpdateCommand.DisposeWith(Disposables);
		OpenHomepageCommand.DisposeWith(Disposables);
	}

	public string CurrentVersion => _updateAppService.CurrentVersion;

	[Reactive]
	public partial bool AutoCheckUpdate { get; set; }

	[Reactive]
	public partial double CheckUpdateIntervalHours { get; set; }

	[Reactive]
	public partial bool IncludePreRelease { get; set; }

	[Reactive]
	public partial string? LatestVersion { get; private set; }

	internal void ApplySettings(AppSettingsDto settings)
	{
		AutoCheckUpdate = settings.AutoCheckUpdate;
		CheckUpdateIntervalHours = settings.CheckUpdateInterval.TotalHours;
		IncludePreRelease = settings.IncludePreRelease;

		PersistSetting(_settingsAppService, this.WhenChanged(static viewModel => viewModel.AutoCheckUpdate), static (current, value) => current with { AutoCheckUpdate = value });
		PersistSetting(_settingsAppService, this.WhenChanged(static viewModel => viewModel.CheckUpdateIntervalHours), static (current, value) => current with { CheckUpdateInterval = TimeSpan.FromHours(value) });
		PersistSetting(_settingsAppService, this.WhenChanged(static viewModel => viewModel.IncludePreRelease), static (current, value) => current with { IncludePreRelease = value });
	}

	internal void StartAutoCheck()
	{
		Forget(AutoCheckAsync);
	}

	private async Task AutoCheckAsync(CancellationToken cancellationToken)
	{
		using PeriodicTimer timer = new(AutoCheckPollInterval, _timeProvider);

		do
		{
			if (await _updateAppService.CheckIfDueAsync(CreateUpdateCheckInput(), cancellationToken) is { } result)
			{
				ShowResult(result, isAutomatic: true);
			}
		}
		while (await timer.WaitForNextTickAsync(cancellationToken));
	}

	[ReactiveCommand]
	private async Task CheckUpdateAsync(CancellationToken cancellationToken = default)
	{
		ShowResult(await _updateAppService.CheckForUpdateAsync(CreateUpdateCheckInput(), cancellationToken), isAutomatic: false);
	}

	[ReactiveCommand(AwaitValueTask = true)]
	private ValueTask OpenHomepageAsync()
	{
		return _launcher.LaunchUriAsync(new Uri(AppConsts.HomepageUrl));
	}

	private UpdateCheckInput CreateUpdateCheckInput()
	{
		return new UpdateCheckInput
		{
			IncludePreRelease = IncludePreRelease,
			Proxy = _connection.CreateProxyOptions()
		};
	}

	private void ShowResult(UpdateCheckResult result, bool isAutomatic)
	{
		LatestVersion = result.LatestVersion;

		if (result is { HasUpdate: true, LatestVersion: { } latestVersion })
		{
			if (isAutomatic && latestVersion == _notifiedVersion)
			{
				return;
			}

			_notifiedVersion = latestVersion;
			_notifications.Show(NatTypeTesterLanguage.Current.Update, NatTypeTesterLanguage.Current.NewVersionAvailable.ToString(latestVersion));
		}
		else if (!isAutomatic)
		{
			_notifications.Show(NatTypeTesterLanguage.Current.Update, NatTypeTesterLanguage.Current.AlreadyLatestVersion, AppNotificationType.Success);
		}
	}
}
