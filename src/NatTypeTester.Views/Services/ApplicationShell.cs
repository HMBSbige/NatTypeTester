namespace NatTypeTester.Views.Services;

internal sealed class ApplicationShell
{
	// Android 每次重建 Activity 都会经工厂新建主视图，弱引用免得留住已销毁的旧视图
	private WeakReference<Control>? _mainView;

	public TopLevel? TopLevel => _mainView is { } reference && reference.TryGetTarget(out Control? mainView) ? TopLevel.GetTopLevel(mainView) : null;

	public T Register<T>(T mainView, MainWindowViewModel model) where T : Control
	{
		_mainView = new WeakReference<Control>(mainView);
		mainView.DataContext = model;
		Dispatcher.UIThread.Post(model.Settings.Initialize, DispatcherPriority.Loaded);
		return mainView;
	}
}
