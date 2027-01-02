using System.Diagnostics.CodeAnalysis;

namespace NatTypeTester.Domain.Shared.Localization;

[LocalizedConfiguration
(
	Default = "en",
	AreIdenticalKeysRequired = true,
	GenerationMode = GenerationMode.Compiled,
	NotificationMode = NotificationMode.CurrentCulturePropertyChanged
)]
public static partial class NatTypeTesterLanguage
{
	public static event EventHandler? CurrentChanged;

	// 要在 SetCurrent 改掉当前区域性之前取；生成的部分带静态构造函数，第一次调用 SetCurrent 时会先初始化
	[SuppressMessage("ApiDesign", "RS0030", Justification = "启动时的当前区域性就是系统区域性")]
	public static CultureInfo SystemCulture { get; } = CultureInfo.CurrentCulture;

	// 和 Current 一起切换的界面区域性与格式区域性。不在界面线程上生成的文本要用这两个值，不能用 CultureInfo.CurrentUICulture/CurrentCulture：
	// 后者存在异步流里，长时间运行的流一直带着启动它那一刻显式设置的值，Avalonia 的调度器也会给每个回调显式设置，切换语言后都不会跟着变
	[SuppressMessage("ApiDesign", "RS0030", Justification = "切换语言之前用启动时的界面区域性")]
	public static CultureInfo UICulture
	{
		get => Volatile.Read(ref field);
		private set => Volatile.Write(ref field, value);
	} = CultureInfo.CurrentUICulture;

	public static CultureInfo FormatCulture
	{
		get => Volatile.Read(ref field);
		private set => Volatile.Write(ref field, value);
	} = SystemCulture;

	[SuppressMessage("ApiDesign", "RS0030", Justification = "界面线程按当前区域性格式化，切换语言时要一起设置")]
	public static void SetCurrent(CultureInfo uiCulture, CultureInfo formatCulture)
	{
		UICulture = uiCulture;
		FormatCulture = formatCulture;
		CultureInfo.DefaultThreadCurrentCulture = formatCulture;
		CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
		// 界面线程上的绑定和视图模型按当前区域性格式化；Avalonia 的调度器会把回调结束时的区域性带给之后的回调
		CultureInfo.CurrentCulture = formatCulture;
		CultureInfo.CurrentUICulture = uiCulture;
		SetCurrent(uiCulture.Name);
		CurrentChanged?.Invoke(null, EventArgs.Empty);
	}
}
