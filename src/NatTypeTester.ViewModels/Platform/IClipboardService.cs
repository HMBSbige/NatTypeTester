namespace NatTypeTester.ViewModels.Platform;

public interface IClipboardService
{
	Task<bool> TrySetTextAsync(string text);
}
