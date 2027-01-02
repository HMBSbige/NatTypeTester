namespace NatTypeTester.ViewModels.Settings;

public sealed partial class ApplicationSettingsViewModel : ViewModelBase
{
	private readonly ISettingsAppService _settingsAppService;
	private readonly ILauncherService _launcher;
	private readonly ILanguageService _languageService;

	public ApplicationSettingsViewModel(ISettingsAppService settingsAppService, ILauncherService launcher, ILanguageService languageService)
	{
		_settingsAppService = settingsAppService;
		_launcher = launcher;
		_languageService = languageService;

		OpenConfigDirectoryCommand.DisposeWith(Disposables);
		ToggleAddressVisibilityCommand.DisposeWith(Disposables);
	}

	public IReadOnlyList<LanguageOptionViewModel> Languages { get; } =
	[
		new(string.Empty, string.Empty),
		.. NatTypeTesterLanguage.SupportedLanguageTags.Select(static name => CultureInfo.GetCultureInfo(name)).Select(static culture => new LanguageOptionViewModel(culture.Name, culture.NativeName))
	];

	[Reactive]
	public partial LanguageOptionViewModel? SelectedLanguage { get; set; }

	[Reactive]
	public partial bool IsAddressHidden { get; private set; } = ConfigurationConsts.DefaultIsAddressHidden;

	public bool CanOpenConfigDirectory => _launcher.CanOpenFolder;

	internal void ApplySettings(AppSettingsDto settings)
	{
		SelectedLanguage = Languages.FirstOrDefault(language => language.CultureName == settings.Language) ?? Languages[0];
		IsAddressHidden = settings.IsAddressHidden;

		IObservable<LanguageOptionViewModel?> selectedLanguage = this.WhenChanged(static viewModel => viewModel.SelectedLanguage);
		PersistSetting(_settingsAppService, selectedLanguage.Map(static language => language?.CultureName), static (current, value) => current with { Language = value });
		PersistSetting(_settingsAppService, this.WhenChanged(static viewModel => viewModel.IsAddressHidden), static (current, value) => current with { IsAddressHidden = value });

		selectedLanguage
			.KeepNotNull()
			.SwitchMap(ResolveCultures)
			.Subscribe(cultures => _languageService.Apply(cultures.Ui, cultures.Format), static exception => RxState.DefaultExceptionHandler.OnNext(exception))
			.DisposeWith(Disposables);
	}

	[ReactiveCommand]
	private void ToggleAddressVisibility()
	{
		IsAddressHidden = !IsAddressHidden;
	}

	[ReactiveCommand(AwaitValueTask = true)]
	private ValueTask OpenConfigDirectoryAsync()
	{
		return _launcher.OpenFolderAsync(ConfigurationConsts.ConfigDirectory);
	}

	private IObservable<(CultureInfo Ui, CultureInfo Format)> ResolveCultures(LanguageOptionViewModel language)
	{
		if (string.IsNullOrEmpty(language.CultureName))
		{
			// 跟随系统时界面语言随系统首选语言变化，数字和日期仍按系统的区域格式
			return _languageService.PreferredLanguage.Map(static tag => (ToCulture(tag), NatTypeTesterLanguage.SystemCulture));
		}

		CultureInfo culture = CultureInfo.GetCultureInfo(language.CultureName);
		return Signal.Return((culture, culture));
	}

	private static CultureInfo ToCulture(string languageTag)
	{
		if (languageTag.Length > 0)
		{
			try
			{
				return CultureInfo.GetCultureInfo(languageTag);
			}
			catch (CultureNotFoundException)
			{
				// .NET 不认识系统给的标签时按系统没有提供处理
			}
		}

		return CultureInfo.InstalledUICulture;
	}
}
