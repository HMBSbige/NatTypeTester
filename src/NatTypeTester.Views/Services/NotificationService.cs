namespace NatTypeTester.Views.Services;

internal sealed class NotificationService(ApplicationShell shell) : INotificationService
{
	private (TopLevel TopLevel, WindowNotificationManager Manager)? _notificationManagerCache;

	private WindowNotificationManager? NotificationManager
	{
		get
		{
			TopLevel? topLevel = shell.TopLevel;

			if (topLevel is null)
			{
				_notificationManagerCache = null;
				return null;
			}

			if (_notificationManagerCache is { } cache && cache.TopLevel == topLevel)
			{
				return cache.Manager;
			}

			WindowNotificationManager manager = CreateNotificationManager(topLevel);
			_notificationManagerCache = (topLevel, manager);
			return manager;
		}
	}

	private static WindowNotificationManager CreateNotificationManager(TopLevel topLevel)
	{
		WindowNotificationManager manager = new(topLevel)
		{
			Position = NotificationPosition.TopRight,
			MaxItems = 3
		};
		manager.ApplyTemplate();
		return manager;
	}

	public void Show(string title, string message, AppNotificationType type)
	{
		NotificationType notificationType = type switch
		{
			AppNotificationType.Success => NotificationType.Success,
			AppNotificationType.Warning => NotificationType.Warning,
			AppNotificationType.Error => NotificationType.Error,
			AppNotificationType.Information => NotificationType.Information
		};

		NotificationManager?.Show(new Notification(title, message, notificationType));
	}
}
