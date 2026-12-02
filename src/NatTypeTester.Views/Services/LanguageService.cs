using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace NatTypeTester.Views.Services;

internal sealed class LanguageService : ILanguageService
{
	public IObservable<string> PreferredLanguage { get; } = Signal.Defer(static () => Avalonia.Application.Current?.PlatformSettings is { } settings
		? Signal.FromEventPattern(handler => settings.PreferredApplicationLanguageChanged += handler, handler => settings.PreferredApplicationLanguageChanged -= handler)
			.Map(_ => settings.PreferredApplicationLanguage)
			.StartWith(settings.PreferredApplicationLanguage)
		: Signal.Return(string.Empty));

	public void Apply(CultureInfo uiCulture, CultureInfo formatCulture)
	{
		NatTypeTesterLanguage.SetCurrent(uiCulture, formatCulture);
		// 启动时是在异步方法里应用配置的语言，SetCurrent 设的当前区域性只留在那条异步流里，方法一让出，界面线程就恢复原来的区域性。
		// Avalonia 的调度器把每个回调结束时的区域性带给之后的回调，所以要在一个普通回调里再设一次；读的是执行时的值，连续切换时以最后一次为准
		Dispatcher.UIThread.Post(static () =>
		{
			CultureInfo.CurrentCulture = NatTypeTesterLanguage.FormatCulture;
			CultureInfo.CurrentUICulture = NatTypeTesterLanguage.UICulture;
		}, DispatcherPriority.Send);
	}
}
