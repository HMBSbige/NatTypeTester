namespace NatTypeTester.Desktop;

internal static class Program
{
	[STAThread]
	public static int Main(string[] args)
	{
		try
		{
			return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
		}
		finally
		{
			AppLocator.GetLocator().Dispose();
		}
	}

	// The previewer looks this method up by name via reflection.
	private static AppBuilder BuildAvaloniaApp()
	{
		AppBuilder builder = AppBuilder.Configure<App>()
			.UsePlatformDetect()
			.UseNatTypeTesterApp()
			.With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.AngleEgl, Win32RenderingMode.Vulkan, Win32RenderingMode.Wgl, Win32RenderingMode.Software] })
			.With(new X11PlatformOptions { RenderingMode = [X11RenderingMode.Vulkan, X11RenderingMode.Egl, X11RenderingMode.Glx, X11RenderingMode.Software] })
			// Skia in SkiaSharp 4 validates Vulkan entry points up to 1.4 by the loader version, so Avalonia's default 1.1 instance is not enough.
			.With(new VulkanOptions { VulkanInstanceCreationOptions = { VulkanVersion = new Version(1, 4, 0) } });
#if DEBUG
		builder = builder.LogToTrace();
#endif
		return builder;
	}
}
