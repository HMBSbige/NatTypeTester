namespace NatTypeTester.ViewModels.Platform;

public interface ILanguageService
{
	// 订阅时先给出当前值，系统首选语言改变时再给出新值；值是 BCP 47 标签，系统没有提供时为空
	IObservable<string> PreferredLanguage { get; }

	// 界面文本用 uiCulture，数字和日期的格式用 formatCulture
	void Apply(CultureInfo uiCulture, CultureInfo formatCulture);
}
