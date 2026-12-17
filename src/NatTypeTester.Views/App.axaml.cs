namespace NatTypeTester.Views;

public class App : Avalonia.Application
{
	public override void Initialize()
	{
		AvaloniaXamlLoader.Load(this);
		ApplyThemeStrings();
		NatTypeTesterLanguage.CurrentChanged += (_, _) => ApplyThemeStrings();
	}

	// 主题的内置菜单文字只有英文；Application.Resources 先于主题被查找，同名资源即可覆盖
	private void ApplyThemeStrings()
	{
		IResourceDictionary resources = Resources;
		resources["StringTextFlyoutCutText"] = NatTypeTesterLanguage.Current.CutText;
		resources["StringTextFlyoutCopyText"] = NatTypeTesterLanguage.Current.Copy;
		resources["StringTextFlyoutPasteText"] = NatTypeTesterLanguage.Current.PasteText;
		resources["StringScrollBarScrollHere"] = NatTypeTesterLanguage.Current.ScrollHere;
		resources["StringScrollBarTop"] = NatTypeTesterLanguage.Current.ScrollTop;
		resources["StringScrollBarBottom"] = NatTypeTesterLanguage.Current.ScrollBottom;
		resources["StringScrollBarPageUp"] = NatTypeTesterLanguage.Current.PageUp;
		resources["StringScrollBarPageDown"] = NatTypeTesterLanguage.Current.PageDown;
		resources["StringScrollBarScrollUp"] = NatTypeTesterLanguage.Current.ScrollUp;
		resources["StringScrollBarScrollDown"] = NatTypeTesterLanguage.Current.ScrollDown;
		resources["StringScrollBarLeftEdge"] = NatTypeTesterLanguage.Current.LeftEdge;
		resources["StringScrollBarRightEdge"] = NatTypeTesterLanguage.Current.RightEdge;
		resources["StringScrollBarPageLeft"] = NatTypeTesterLanguage.Current.PageLeft;
		resources["StringScrollBarPageRight"] = NatTypeTesterLanguage.Current.PageRight;
		resources["StringScrollBarScrollLeft"] = NatTypeTesterLanguage.Current.ScrollLeft;
		resources["StringScrollBarScrollRight"] = NatTypeTesterLanguage.Current.ScrollRight;
	}

	public override void OnFrameworkInitializationCompleted()
	{
		static T CreateRoot<T>(T root) where T : Control
		{
			ApplicationShell shell = AppLocator.Current.GetRequiredService<ApplicationShell>();
			return shell.Register(root, AppLocator.Current.GetRequiredService<MainWindowViewModel>());
		}

		if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
		{
			desktop.MainWindow = CreateRoot(new MainWindow());
		}
		else if (ApplicationLifetime is IActivityApplicationLifetime activity)
		{
			activity.MainViewFactory = () => CreateRoot(new MainView());
		}
		else if (ApplicationLifetime is ISingleViewApplicationLifetime singleViewPlatform)
		{
			singleViewPlatform.MainView = CreateRoot(new MainView());
		}

		base.OnFrameworkInitializationCompleted();
	}
}
