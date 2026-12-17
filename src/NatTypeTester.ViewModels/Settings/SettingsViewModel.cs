namespace NatTypeTester.ViewModels.Settings;

public sealed partial class SettingsViewModel(ApplicationSettingsViewModel application, ConnectionSettingsViewModel connection, StunServerSettingsViewModel stunServer, UpdateSettingsViewModel update,
	ISettingsAppService settingsAppService) : ViewModelBase
{
	private bool _initializationStarted;

	public ApplicationSettingsViewModel Application { get; } = application;

	public ConnectionSettingsViewModel Connection { get; } = connection;

	public StunServerSettingsViewModel StunServer { get; } = stunServer;

	public UpdateSettingsViewModel Update { get; } = update;

	[Reactive]
	public partial bool IsInitialized { get; private set; }

	public void ApplySettings(AppSettingsDto settings)
	{
		if (IsInitialized)
		{
			return;
		}

		Application.ApplySettings(settings);
		Connection.ApplySettings(settings);
		StunServer.ApplySettings(settings);
		Update.ApplySettings(settings);

		IsInitialized = true;
	}

	public void Initialize()
	{
		if (_initializationStarted || IsInitialized)
		{
			return;
		}

		_initializationStarted = true;
		Forget(InitializeAsync);
	}

	private async Task InitializeAsync(CancellationToken cancellationToken)
	{
		ApplySettings(await settingsAppService.GetAsync(cancellationToken));
		Update.StartAutoCheck();
	}
}
