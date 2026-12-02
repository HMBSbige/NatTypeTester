namespace NatTypeTester.ViewModels;

public sealed class MainWindowViewModel(RFC5780ViewModel rfc5780, RFC3489ViewModel rfc3489, SettingsViewModel settings, ISettingsAppService settingsAppService) : ViewModelBase
{
	private bool _startupTasksStarted;

	public RFC5780ViewModel RFC5780 { get; } = rfc5780;

	public RFC3489ViewModel RFC3489 { get; } = rfc3489;

	public SettingsViewModel Settings { get; } = settings;

	public void RunStartupTasks()
	{
		if (_startupTasksStarted)
		{
			return;
		}

		_startupTasksStarted = true;
		Forget(RunStartupTasksAsync);
	}

	private async Task RunStartupTasksAsync(CancellationToken cancellationToken)
	{
		Settings.ApplySettings(await settingsAppService.GetAsync(cancellationToken));
		Settings.StartAutoCheck();
	}
}
