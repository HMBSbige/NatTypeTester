using Avalonia.Interactivity;
using NatTypeTester.ViewModels.Stun;

namespace NatTypeTester.Views.Views;

// 网卡和地址随时可能变化，每次显示和展开时重新枚举；不在视图模型构造时枚举，免得拖慢启动
public partial class LocalEndPointField : UserControl
{
	public LocalEndPointField()
	{
		InitializeComponent();
	}

	protected override void OnLoaded(RoutedEventArgs e)
	{
		base.OnLoaded(e);
		RefreshLocalEndPoints();
	}

	private void OnDropDownOpened(object? sender, EventArgs e)
	{
		RefreshLocalEndPoints();
	}

	private void RefreshLocalEndPoints()
	{
		if (DataContext is StunTestViewModelBase viewModel)
		{
			viewModel.RefreshLocalEndPoints();
		}
	}
}
