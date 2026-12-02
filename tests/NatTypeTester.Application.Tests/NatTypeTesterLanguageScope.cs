using NatTypeTester.Domain.Shared.Localization;

namespace NatTypeTester.Application.Tests;

// 语言和默认区域性是进程级的：用它的测试要标 [NotInParallel]，否则并行的测试会读到切换后的语言
internal sealed class NatTypeTesterLanguageScope : IDisposable
{
	private readonly CultureInfo _uiCulture = NatTypeTesterLanguage.UICulture;
	private readonly CultureInfo _formatCulture = NatTypeTesterLanguage.FormatCulture;
	private readonly CultureInfo? _defaultUICulture = CultureInfo.DefaultThreadCurrentUICulture;
	private readonly CultureInfo? _defaultCulture = CultureInfo.DefaultThreadCurrentCulture;
	private readonly CultureInfo _currentUICulture = CultureInfo.CurrentUICulture;
	private readonly CultureInfo _currentCulture = CultureInfo.CurrentCulture;

	public NatTypeTesterLanguageScope(CultureInfo uiCulture, CultureInfo formatCulture)
	{
		NatTypeTesterLanguage.SetCurrent(uiCulture, formatCulture);
	}

	public void Dispose()
	{
		NatTypeTesterLanguage.SetCurrent(_uiCulture, _formatCulture);
		CultureInfo.DefaultThreadCurrentUICulture = _defaultUICulture;
		CultureInfo.DefaultThreadCurrentCulture = _defaultCulture;
		CultureInfo.CurrentUICulture = _currentUICulture;
		CultureInfo.CurrentCulture = _currentCulture;
	}
}
