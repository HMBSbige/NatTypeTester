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
	protected override void OnCreate(Bundle? savedInstanceState)
	{
		base.OnCreate(savedInstanceState);
		// Avalonia 在基类初始化时接入新旧系统返回事件，先让当前页面处理返回。
		BackRequested += (_, e) =>
		{
			if (!e.Handled)
			{
				e.Handled = MoveTaskToBack(true);
			}
		};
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
