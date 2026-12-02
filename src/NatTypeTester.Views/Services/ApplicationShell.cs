namespace NatTypeTester.Views.Services;

internal sealed class ApplicationShell(IServiceProvider serviceProvider)
{
	// Android 每次重建 Activity 都会经工厂新建主视图，弱引用免得留住已销毁的旧视图
	private WeakReference<Control>? _mainView;

	public TopLevel? TopLevel => _mainView is { } reference && reference.TryGetTarget(out Control? mainView) ? TopLevel.GetTopLevel(mainView) : null;

	public MainWindow CreateMainWindow()
	{
		return Register(new MainWindow { DataContext = serviceProvider.GetRequiredService<MainWindowViewModel>() });
	}

	public MainView CreateMainView()
	{
		return Register(new MainView { DataContext = serviceProvider.GetRequiredService<MainWindowViewModel>() });
	}

	private T Register<T>(T mainView) where T : Control
	{
		_mainView = new WeakReference<Control>(mainView);
		return mainView;
	}
}
