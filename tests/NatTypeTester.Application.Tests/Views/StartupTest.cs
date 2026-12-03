using Avalonia;
using Avalonia.Headless;
using NatTypeTester.Views.Infrastructure;
using ReactiveUI;
using ReactiveUI.Primitives.Concurrency;
using Splat;

namespace NatTypeTester.Application.Tests.Views;

[NotInParallel]
public sealed class StartupTest
{
	[Test]
	public async Task AppInitializesAsync(CancellationToken cancellationToken)
	{
		IDependencyResolver locator = AppLocator.GetLocator();
		ISequencer mainThreadScheduler = RxSchedulers.MainThreadScheduler;

		try
		{
			await using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(StartupTest), AvaloniaTestIsolationLevel.PerTest);

			await Assert.That(await session.Dispatch(static () => Avalonia.Application.Current is App, cancellationToken)).IsTrue();
		}
		finally
		{
			RxSchedulers.MainThreadScheduler = mainThreadScheduler;
			AppLocator.SetLocator(locator);
		}
	}

	// HeadlessUnitTestSession 按名称反射查找这个方法
	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder.Configure<App>()
			.UseHeadless(new AvaloniaHeadlessPlatformOptions())
			.UseNatTypeTesterApp();
	}
}
