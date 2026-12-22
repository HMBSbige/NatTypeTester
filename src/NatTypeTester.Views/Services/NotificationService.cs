using System.Runtime.CompilerServices;

namespace NatTypeTester.Views.Services;

internal sealed class NotificationService(ApplicationShell shell) : INotificationService
{
	private readonly ConditionalWeakTable<TopLevel, WindowNotificationManager> _managers = new();

	public void Show(string title, string message, AppNotificationType type)
	{
		if (shell.TopLevel is not { } topLevel)
		{
			return;
		}

		NotificationType notificationType = type switch
		{
			AppNotificationType.Success => NotificationType.Success,
			AppNotificationType.Warning => NotificationType.Warning,
			AppNotificationType.Error => NotificationType.Error,
			AppNotificationType.Information => NotificationType.Information
		};

		_managers.GetOrAdd(topLevel, CreateNotificationManager).Show(new Notification(title, message, notificationType));
	}

	private static WindowNotificationManager CreateNotificationManager(TopLevel topLevel)
	{
		WindowNotificationManager manager = new(topLevel) { MaxItems = 3 };
		manager.ApplyTemplate();
		return manager;
	}
}
