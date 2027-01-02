using NatTypeTester.Domain.Shared.Localization;
using NatTypeTester.ViewModels.Settings;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace NatTypeTester.Application.Tests.ViewModels;

public sealed class ApplicationSettingsViewModelTest
{
	[Test]
	public async Task SystemLanguageChangesOnlyApplyWhenFollowingTheSystemAsync(CancellationToken cancellationToken)
	{
		using BehaviorSignal<string> preferred = new("en-US");
		ILanguageServiceMock language = ILanguageService.Mock();
		language.PreferredLanguage.Returns(preferred);
		SettingsAppService settings = new(new FakeConfigManager());
		using ApplicationSettingsViewModel model = new(settings, ILauncherService.Mock(), language);
		model.ApplySettings(await settings.GetAsync(cancellationToken));
		LanguageOptionViewModel? followSystem = model.SelectedLanguage;
		language.Apply(CultureInfo.GetCultureInfo("en-US"), NatTypeTesterLanguage.SystemCulture).WasCalled(Times.Once);

		model.SelectedLanguage = model.Languages.Single(static option => option.CultureName == "zh-Hans");
		CultureInfo chinese = CultureInfo.GetCultureInfo("zh-Hans");
		language.Apply(chinese, chinese).WasCalled(Times.Once);
		preferred.OnNext("de-DE");
		CultureInfo german = CultureInfo.GetCultureInfo("de-DE");
		language.Apply(german, Any()).WasNeverCalled();

		model.SelectedLanguage = followSystem;
		language.Apply(german, NatTypeTesterLanguage.SystemCulture).WasCalled(Times.Once);
	}

	[Test]
	public async Task OpenConfigDirectoryReportsLauncherFailuresAsync(CancellationToken cancellationToken)
	{
		TaskCompletionSource opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
		ILauncherServiceMock launcher = ILauncherService.Mock();
		launcher.OpenFolderAsync(ConfigurationConsts.ConfigDirectory).ReturnsAsync(new ValueTask(opened.Task));
		using ApplicationSettingsViewModel model = new(new SettingsAppService(new FakeConfigManager()), launcher, ILanguageService.Mock());
		Task<Exception> notification = model.OpenConfigDirectoryCommand.ThrownExceptions.FirstAsync(cancellationToken);
		Task opening = model.OpenConfigDirectoryCommand.Execute().ToTask(cancellationToken);

		await Assert.That(opening.IsCompleted).IsFalse();
		UnauthorizedAccessException error = new();
		opened.SetException(error);
		await Assert.That(opening).Throws<UnauthorizedAccessException>();
		await Assert.That(await notification).IsSameReferenceAs(error);
	}

	[Test]
	public async Task AddressesAreHiddenUntilTheUserChoosesToShowThemAsync(CancellationToken cancellationToken)
	{
		SettingsAppService settings = new(new FakeConfigManager(new AppConfig { Language = "en" }));
		using (ApplicationSettingsViewModel first = new(settings, ILauncherService.Mock(), ILanguageService.Mock()))
		{
			first.ApplySettings(await settings.GetAsync(cancellationToken));
			await Assert.That(first.IsAddressHidden).IsTrue();
			await first.ToggleAddressVisibilityCommand.Execute().ToTask(cancellationToken);
		}

		using ApplicationSettingsViewModel next = new(settings, ILauncherService.Mock(), ILanguageService.Mock());
		next.ApplySettings(await settings.GetAsync(cancellationToken));
		await Assert.That(next.IsAddressHidden).IsFalse();
	}
}
