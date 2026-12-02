using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using System.Diagnostics;

namespace NatTypeTester.Views.Infrastructure;

internal sealed class NotificationExceptionHandler(INotificationService notificationService) : IDisposable
{
	private IDisposable? _subscription;

	public static Signal<Exception> ExceptionSignal { get; } = new();

	public void Install()
	{
		_subscription ??= ExceptionSignal
			.ObserveOn(RxSchedulers.MainThreadScheduler)
			.Subscribe(Handle);
	}

	public void Dispose()
	{
		_subscription?.Dispose();
	}

	// 超时不是用户取消：HttpClient 超时抛带着 TimeoutException 的 TaskCanceledException，连不上 STUN 代理时直接抛 TimeoutException
	internal void Handle(Exception exception)
	{
		switch (exception)
		{
			case TimeoutException or OperationCanceledException { InnerException: TimeoutException }:
			{
				notificationService.Show(NatTypeTesterLanguage.Current.Error, NatTypeTesterLanguage.Current.RequestTimedOut, AppNotificationType.Error);
				break;
			}
			case OperationCanceledException:
			{
				break;
			}
			default:
			{
				Debug.WriteLine(exception);
				notificationService.Show(NatTypeTesterLanguage.Current.Error, exception.Message, AppNotificationType.Error);
				break;
			}
		}
	}
}
