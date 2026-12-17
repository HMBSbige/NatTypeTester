using System.Net;

namespace NatTypeTester.ViewModels;

public sealed partial class MainWindowViewModel : ViewModelBase
{
	private readonly IClipboardService _clipboard;
	private readonly INotificationService _notifications;

	public MainWindowViewModel(RFC5780ViewModel rfc5780, RFC3489ViewModel rfc3489, SettingsViewModel settings, IClipboardService clipboard, INotificationService notifications)
	{
		RFC5780 = rfc5780;
		RFC3489 = rfc3489;
		Settings = settings;
		_clipboard = clipboard;
		_notifications = notifications;
		CopyEndPointCommand.DisposeWith(Disposables);
	}

	public RFC5780ViewModel RFC5780 { get; }

	public RFC3489ViewModel RFC3489 { get; }

	public SettingsViewModel Settings { get; }

	[Reactive(nameof(ActiveTest))]
	public partial bool IsLegacy { get; set; }

	public StunTestViewModelBase ActiveTest => IsLegacy ? RFC3489 : RFC5780;

	[Reactive]
	public partial bool IsSettingsOpen { get; private set; }

	public void OpenSettings()
	{
		IsSettingsOpen = true;
	}

	public bool TryGoBack()
	{
		if (!IsSettingsOpen)
		{
			return false;
		}

		IsSettingsOpen = false;
		return true;
	}

	[ReactiveCommand]
	private async Task<bool> CopyEndPointAsync(IPEndPoint endPoint, CancellationToken cancellationToken = default)
	{
		bool copied = await _clipboard.TrySetTextAsync(endPoint.ToString());
		if (!copied && !cancellationToken.IsCancellationRequested)
		{
			_notifications.Show(NatTypeTesterLanguage.Current.Error, NatTypeTesterLanguage.Current.ClipboardFailed, AppNotificationType.Error);
		}

		return copied;
	}
}
