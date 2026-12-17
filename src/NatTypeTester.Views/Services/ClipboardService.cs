using Avalonia.Input.Platform;

namespace NatTypeTester.Views.Services;

internal sealed class ClipboardService(ApplicationShell shell) : IClipboardService
{
	public async Task<bool> TrySetTextAsync(string text)
	{
		if (shell.TopLevel?.Clipboard is not { } clipboard)
		{
			return false;
		}

		try
		{
			await clipboard.SetTextAsync(text);
			return true;
		}
		catch (Exception)
		{
			// 剪贴板被占用时，各平台抛出的异常类型不同。
			return false;
		}
	}
}
