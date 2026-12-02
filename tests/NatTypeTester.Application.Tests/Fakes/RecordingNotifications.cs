using System.Collections.Concurrent;

namespace NatTypeTester.Application.Tests.Fakes;

internal sealed record ShownNotification(string Title, string Message, AppNotificationType Type);

internal sealed class RecordingNotifications : INotificationService
{
	public ConcurrentQueue<ShownNotification> Shown { get; } = new();

	public void Show(string title, string message, AppNotificationType type = AppNotificationType.Information)
	{
		Shown.Enqueue(new ShownNotification(title, message, type));
	}
}
