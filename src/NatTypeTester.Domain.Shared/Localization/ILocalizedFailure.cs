namespace NatTypeTester.Domain.Shared.Localization;

// 给用户看的失败原因；文本每次读取时按当前语言生成，界面要一直显示时保存原因，切换语言后重新读取
public interface ILocalizedFailure
{
	// 不一定在界面线程上读取，数字要按 NatTypeTesterLanguage.FormatCulture 格式化
	string DisplayText { get; }
}
