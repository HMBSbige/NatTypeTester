using NatTypeTester.Domain.Shared.Localization;
using NatTypeTester.Views.Infrastructure;

namespace NatTypeTester.Application.Tests.Views;

public sealed class NotificationExceptionHandlerTest
{
	// 前者是 HttpClient 超时时抛的异常，后者是连不上 STUN 代理时抛的
	[Test]
	public void TimeoutShowsRequestTimedOut()
	{
		INotificationServiceMock notifications = INotificationService.Mock();
		using NotificationExceptionHandler handler = new(notifications);

		handler.Handle(new TaskCanceledException("The request was canceled.", new TimeoutException()));
		handler.Handle(new TimeoutException("Connecting the proxy timed out."));

		notifications.Show(NatTypeTesterLanguage.Current.Error.ToString(), NatTypeTesterLanguage.Current.RequestTimedOut.ToString(), AppNotificationType.Error).WasCalled(Times.Exactly(2));
		notifications.VerifyNoOtherCalls();
	}

	[Test]
	public void UserCancellationShowsNothing()
	{
		INotificationServiceMock notifications = INotificationService.Mock();
		using NotificationExceptionHandler handler = new(notifications);

		handler.Handle(new OperationCanceledException());

		notifications.Show(AnyArgs()).WasNeverCalled();
	}
}
