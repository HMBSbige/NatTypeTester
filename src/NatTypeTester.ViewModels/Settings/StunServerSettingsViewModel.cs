namespace NatTypeTester.ViewModels.Settings;

public sealed partial class StunServerSettingsViewModel : ViewModelBase
{
	private readonly ISettingsAppService _settingsAppService;
	private readonly ConnectionSettingsViewModel _connection;
	private readonly IStunServerListAppService _stunServerListAppService;
	private readonly INotificationService _notifications;

	public StunServerSettingsViewModel(ISettingsAppService settingsAppService, ConnectionSettingsViewModel connection, IStunServerListAppService stunServerListAppService, INotificationService notifications)
	{
		_settingsAppService = settingsAppService;
		_connection = connection;
		_stunServerListAppService = stunServerListAppService;
		_notifications = notifications;

		AddStunServerCommand.DisposeWith(Disposables);
		DeleteStunServerCommand.DisposeWith(Disposables);
		LoadStunServerListCommand.DisposeWith(Disposables);
	}

	[Reactive]
	public partial ObservableCollection<string> StunServers { get; private set; } = [];

	[Reactive]
	public partial string CurrentStunServer { get; set; } = string.Empty;

	[Reactive]
	public partial string? StunServerListUri { get; set; }

	internal void ApplySettings(AppSettingsDto settings)
	{
		ReplaceStunServers(settings.StunServers);
		CurrentStunServer = string.IsNullOrEmpty(settings.CurrentStunServer) && StunServers.Count > 0
			? StunServers[0]
			: settings.CurrentStunServer ?? string.Empty;

		StunServerListUri = settings.StunServerListUri;

		RegisterPersistence();
	}

	[ReactiveCommand]
	private void AddStunServer()
	{
		if (_stunServerListAppService.Normalize(CurrentStunServer) is not { } server)
		{
			return;
		}

		CurrentStunServer = server;

		if (IndexOfCurrentStunServer() >= 0)
		{
			return;
		}

		StunServers.Add(CurrentStunServer);
	}

	[ReactiveCommand]
	private void DeleteStunServer()
	{
		int index = IndexOfCurrentStunServer();

		if (index < 0)
		{
			return;
		}

		StunServers.RemoveAt(index);

		CurrentStunServer = StunServers.Count switch
		{
			0 => string.Empty,
			_ when index < StunServers.Count => StunServers[index],
			_ => StunServers[^1]
		};
	}

	[ReactiveCommand]
	private async Task LoadStunServerListAsync(CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrWhiteSpace(StunServerListUri))
		{
			return;
		}

		LoadStunServerListInput input = new()
		{
			Uri = StunServerListUri,
			Proxy = _connection.CreateProxyOptions()
		};
		IReadOnlyList<string> validServers = await _stunServerListAppService.LoadAsync(input, cancellationToken);

		if (validServers.Count is 0)
		{
			_notifications.Show(NatTypeTesterLanguage.Current.StunServerList, NatTypeTesterLanguage.Current.StunServerListEmpty, AppNotificationType.Error);
			return;
		}

		ReplaceStunServers(validServers);
		_notifications.Show(NatTypeTesterLanguage.Current.StunServerList, NatTypeTesterLanguage.Current.StunServerListLoaded.ToString(validServers.Count), AppNotificationType.Success);
	}

	private void ReplaceStunServers(IReadOnlyList<string> servers)
	{
		if (StunServers.SequenceEqual(servers))
		{
			return;
		}

		StunServers = [.. servers];
	}

	private void RegisterPersistence()
	{
		PersistSetting(_settingsAppService, this.WhenChanged(static viewModel => viewModel.CurrentStunServer), static (current, value) => current with { CurrentStunServer = value });

		// 在界面线程上取快照：保存可能在别的线程执行，那时集合可能正被修改
		PersistSetting
		(
			_settingsAppService,
			this.WhenChanged(static viewModel => viewModel.StunServers)
				.Map
				(static servers => servers.ObserveCollectionChanges()
					.MapWith(servers, static (currentServers, _) => currentServers)
					.Prepend(servers)
				)
				.SwitchTo()
				.Map(static IReadOnlyList<string> (servers) => [.. servers]),
			static (current, value) => current with { StunServers = value }
		);

		PersistSetting(_settingsAppService, this.WhenChanged(static viewModel => viewModel.StunServerListUri), static (current, value) => current with { StunServerListUri = value });
	}

	private int IndexOfCurrentStunServer()
	{
		for (int index = 0; index < StunServers.Count; index++)
		{
			if (StringComparer.OrdinalIgnoreCase.Equals(StunServers[index], CurrentStunServer))
			{
				return index;
			}
		}

		return -1;
	}
}
