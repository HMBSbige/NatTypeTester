using Avalonia.Threading;
using NatTypeTester.Views.Services;

namespace NatTypeTester.Application.Tests.Views;

[NotInParallel]
[ClassDataSource<HeadlessSession>(Shared = SharedType.PerTestSession)]
public sealed class LanguageServiceTest(HeadlessSession session)
{
	private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
	private static readonly CultureInfo Chinese = CultureInfo.GetCultureInfo("zh-CN");
	private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

	// 启动时在异步方法里应用配置的语言，之后界面线程上的普通回调也要按它格式化
	[Test]
	public async Task LanguageAppliedInAnAsyncMethodStaysOnTheUIThreadAsync(CancellationToken cancellationToken)
	{
		(string Ui, string Format) cultures = await session.DispatchAsync(async () =>
		{
			using NatTypeTesterLanguageScope language = new(English, English);
			await ApplyInAsyncMethodAsync(new LanguageService());
			return await Dispatcher.UIThread.InvokeAsync(static () => (CultureInfo.CurrentUICulture.Name, CultureInfo.CurrentCulture.Name));
		}, cancellationToken);

		await Assert.That(cultures).IsEqualTo((Chinese.Name, German.Name));
	}

	private static async Task ApplyInAsyncMethodAsync(LanguageService service)
	{
		await Task.Yield();
		service.Apply(Chinese, German);
		await Task.Yield();
	}
}
