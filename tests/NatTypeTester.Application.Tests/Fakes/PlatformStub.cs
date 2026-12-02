namespace NatTypeTester.Application.Tests.Fakes;

internal sealed class PlatformStub : ILauncherService, INotificationService, ILanguageService
{
	public bool CanOpenFolder => true;

	public IObservable<string> PreferredLanguage { get; } = Signal.Return(string.Empty);

	public ValueTask LaunchUriAsync(Uri uri)
	{
		return ValueTask.CompletedTask;
	}

	public ValueTask OpenFolderAsync(string path)
	{
		return ValueTask.CompletedTask;
	}

	public void Show(string title, string message, AppNotificationType type = AppNotificationType.Information)
	{
	}

	public void Apply(CultureInfo uiCulture, CultureInfo formatCulture)
	{
	}
}
