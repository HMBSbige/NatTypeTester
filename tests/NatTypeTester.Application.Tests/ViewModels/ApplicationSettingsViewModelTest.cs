using NatTypeTester.ViewModels.Settings;

namespace NatTypeTester.Application.Tests.ViewModels;

public sealed class ApplicationSettingsViewModelTest
{
	[Test]
	public async Task AddressesAreHiddenUntilTheUserChoosesToShowThemAsync(CancellationToken cancellationToken)
	{
		SettingsAppService settings = new(new FakeConfigManager(new AppConfig { Language = "en" }));
		using (ApplicationSettingsViewModel first = new(settings, ILauncherService.Mock(), ILanguageService.Mock()))
		{
			first.ApplySettings(await settings.GetAsync(cancellationToken));
			await Assert.That(first.IsAddressHidden).IsTrue();
			first.IsAddressHidden = false;
		}

		using ApplicationSettingsViewModel next = new(settings, ILauncherService.Mock(), ILanguageService.Mock());
		next.ApplySettings(await settings.GetAsync(cancellationToken));
		await Assert.That(next.IsAddressHidden).IsFalse();
	}
}
