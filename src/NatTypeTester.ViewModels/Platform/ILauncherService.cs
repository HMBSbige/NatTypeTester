namespace NatTypeTester.ViewModels.Platform;

public interface ILauncherService
{
	bool CanOpenFolder { get; }

	ValueTask LaunchUriAsync(Uri uri);

	ValueTask OpenFolderAsync(string path);
}
