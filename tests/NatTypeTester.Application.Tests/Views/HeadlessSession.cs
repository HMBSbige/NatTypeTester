using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using NatTypeTester.Views.Infrastructure;
using ReactiveUI;
using ReactiveUI.Primitives.Concurrency;
using Splat;

namespace NatTypeTester.Application.Tests.Views;

// 全局语言对象可能仍有上一个窗口的绑定。每次重建应用，但所有窗口和语言通知必须共用同一条 UI 线程。
public sealed class HeadlessSession : IAsyncDisposable
{
	private readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(HeadlessSession), AvaloniaTestIsolationLevel.PerTest);

	public async Task<T> DispatchAsync<T>(Func<Task<T>> test, CancellationToken cancellationToken)
	{
		IDependencyResolver locator = AppLocator.GetLocator();
		ISequencer mainThreadScheduler = RxSchedulers.MainThreadScheduler;
		try
		{
			return await _session.Dispatch(() =>
			{
				RxSchedulers.MainThreadScheduler = AvaloniaScheduler.For(Dispatcher.UIThread);
				return test();
			}, cancellationToken);
		}
		finally
		{
			RxSchedulers.MainThreadScheduler = mainThreadScheduler;
			AppLocator.SetLocator(locator);
		}
	}

	public ValueTask DisposeAsync()
	{
		return _session.DisposeAsync();
	}

	// HeadlessUnitTestSession 按名称反射查找这个方法
	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder.Configure<App>()
			.UseHeadless(new AvaloniaHeadlessPlatformOptions())
			.UseNatTypeTesterApp();
	}
}
