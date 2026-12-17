using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using ReactiveUI;
using ReactiveUI.Avalonia.Splat;
using ReactiveUI.Primitives.Concurrency;
using Splat;

namespace NatTypeTester.Application.Tests.Views;

// 全局语言对象可能仍有上一个窗口的绑定。共用应用和 UI 线程，每个测试单独创建窗口和视图模型。
public sealed class HeadlessSession : IAsyncDisposable
{
	private readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(HeadlessSession), AvaloniaTestIsolationLevel.PerAssembly);
	private IDependencyResolver? _appLocator;

	public async Task<T> DispatchAsync<T>(Func<Task<T>> test, CancellationToken cancellationToken)
	{
		IDependencyResolver locator = AppLocator.GetLocator();
		ISequencer mainThreadScheduler = RxSchedulers.MainThreadScheduler;
		try
		{
			if (_appLocator is not null)
			{
				AppLocator.SetLocator(_appLocator);
			}

			return await _session.Dispatch(() =>
			{
				_appLocator ??= AppLocator.GetLocator();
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
		_appLocator?.Dispose();
		return _session.DisposeAsync();
	}

	// HeadlessUnitTestSession 按名称反射查找这个方法
	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder.Configure<App>()
			.UseHeadless(new AvaloniaHeadlessPlatformOptions())
			// 不注册生产环境的通知处理器，否则它可能接管整个测试进程的未处理异常。
			.UseReactiveUIWithMicrosoftDependencyResolver(static services =>
			{
				AppLocator.CurrentMutable.InitializeSplat();
				services.AddViews();
			});
	}
}
