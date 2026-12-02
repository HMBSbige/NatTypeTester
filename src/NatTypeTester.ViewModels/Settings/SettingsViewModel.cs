namespace NatTypeTester.ViewModels.Settings;

public sealed partial class SettingsViewModel(ApplicationSettingsViewModel application, ConnectionSettingsViewModel connection, StunServerSettingsViewModel stunServer, UpdateSettingsViewModel update) : ViewModelBase
{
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

	public void StartAutoCheck()
	{
		Update.StartAutoCheck();
	}
}
