using Avalonia.Headless;
using Avalonia.Threading;
using NatTypeTester.Views.Services;

namespace NatTypeTester.Application.Tests.Views;

[NotInParallel]
public sealed class LanguageServiceTest
{
	private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
	private static readonly CultureInfo Chinese = CultureInfo.GetCultureInfo("zh-CN");
	private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

	// 启动时在异步方法里应用配置的语言，之后界面线程上的普通回调也要按它格式化
	[Test]
	public async Task LanguageAppliedInAnAsyncMethodStaysOnTheUIThreadAsync()
	{
		using NatTypeTesterLanguageScope language = new(English, English);
		// 测试在会话线程上继续执行，同步的 Dispose 会在这个线程上等它自己结束
		await using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(HeadlessApp), AvaloniaTestIsolationLevel.PerTest);
		LanguageService service = new();

		(string Ui, string Format) cultures = await session.Dispatch(async () =>
		{
			await ApplyInAsyncMethodAsync(service);
			return await Dispatcher.UIThread.InvokeAsync(static () => (CultureInfo.CurrentUICulture.Name, CultureInfo.CurrentCulture.Name));
		}, CancellationToken.None);

		await Assert.That(cultures).IsEqualTo((Chinese.Name, German.Name));
	}

	private static async Task ApplyInAsyncMethodAsync(LanguageService service)
	{
		await Task.Yield();
		service.Apply(Chinese, German);
		await Task.Yield();
	}

	private sealed class HeadlessApp : Avalonia.Application;
}
