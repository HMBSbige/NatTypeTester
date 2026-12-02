using NatTypeTester.Domain.Shared.Localization;
using NatTypeTester.Views.Infrastructure;

namespace NatTypeTester.Application.Tests.Views;

public sealed class NotificationExceptionHandlerTest
{
	// 前者是 HttpClient 超时时抛的异常，后者是连不上 STUN 代理时抛的
	[Test]
	public async Task TimeoutShowsRequestTimedOutAsync()
	{
		RecordingNotifications notifications = new();
		using NotificationExceptionHandler handler = new(notifications);

		handler.Handle(new TaskCanceledException("The request was canceled.", new TimeoutException()));
		handler.Handle(new TimeoutException("Connecting the proxy timed out."));

		ShownNotification timedOut = new(NatTypeTesterLanguage.Current.Error, NatTypeTesterLanguage.Current.RequestTimedOut, AppNotificationType.Error);
		await Assert.That(notifications.Shown).IsEquivalentTo([timedOut, timedOut]);
	}

	[Test]
	public async Task UserCancellationShowsNothingAsync()
	{
		RecordingNotifications notifications = new();
		using NotificationExceptionHandler handler = new(notifications);

		handler.Handle(new OperationCanceledException());

		await Assert.That(notifications.Shown).IsEmpty();
	}
}
