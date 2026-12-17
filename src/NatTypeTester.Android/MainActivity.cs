namespace NatTypeTester.Android;

[Activity
(
	Label = "NatTypeTester",
	Theme = "@style/MyTheme.NoActionBar",
	Icon = "@drawable/icon",
	MainLauncher = true,
	ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode
)]
public class MainActivity : AvaloniaMainActivity
{
	public override void OnBackPressed()
	{
		if (!App.TryGoBack())
		{
			MoveTaskToBack(true);
		}
	}
}

[Application]
public class AndroidApp(nint javaReference, JniHandleOwnership transfer) : AvaloniaAndroidApplication<App>(javaReference, transfer)
{
	protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
	{
		builder = base.CustomizeAppBuilder(builder)
			.UseNatTypeTesterApp()
			.With(CreateFontManagerOptions());
#if DEBUG
		builder = builder.LogToTrace();
#endif
		return builder;
	}

	private static FontManagerOptions CreateFontManagerOptions()
	{
		using SKTypeface? zhHans = SKFontManager.Default.MatchCharacter(string.Empty, ["zh-Hans"], '这');

		return zhHans is null ? new FontManagerOptions() : new FontManagerOptions { FontFallbacks = [new FontFallback { FontFamily = new FontFamily(zhHans.FamilyName) }] };
	}
}
