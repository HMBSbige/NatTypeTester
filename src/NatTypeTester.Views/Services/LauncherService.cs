using Avalonia.Platform.Storage;

namespace NatTypeTester.Views.Services;

internal sealed class LauncherService(ApplicationShell shell) : ILauncherService
{
	public bool CanOpenFolder => OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();

	public async ValueTask LaunchUriAsync(Uri uri)
	{
		if (shell.TopLevel is not { } topLevel || !await topLevel.Launcher.LaunchUriAsync(uri))
		{
			throw new InvalidOperationException(NatTypeTesterLanguage.Current.OpenFailed.ToString(uri.AbsoluteUri));
		}
	}

	public async ValueTask OpenFolderAsync(string path)
	{
		DirectoryInfo directory = Directory.CreateDirectory(path);

		if (shell.TopLevel is not { } topLevel || !await topLevel.Launcher.LaunchDirectoryInfoAsync(directory))
		{
			throw new InvalidOperationException(NatTypeTesterLanguage.Current.OpenFailed.ToString(directory.FullName));
		}
	}
}
