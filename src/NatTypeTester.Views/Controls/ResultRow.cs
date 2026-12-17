using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using FluentIcons.Common;
using NatTypeTester.ViewModels.Stun;
using System.Windows.Input;

namespace NatTypeTester.Views.Controls;

public sealed partial class ResultRow : TemplatedControl
{
	public static IValueConverter ActionIcon { get; } = new FuncValueConverter<ResultRowState, Icon>(static state => state.HasResult ? Icon.ArrowClockwise : Icon.Play);

	[GeneratedStyledProperty]
	public partial Icon Icon { get; set; }

	[GeneratedStyledProperty]
	public partial string? Header { get; set; }

	[GeneratedStyledProperty]
	public partial ResultRowState State { get; set; }

	[GeneratedStyledProperty]
	public partial ICommand? Command { get; set; }

	[GeneratedStyledProperty]
	public partial object? CommandParameter { get; set; }

	// 单项测试按钮只有图标，提示和读屏名称都用它
	[GeneratedStyledProperty]
	public partial string? CommandName { get; set; }

	protected override void OnTapped(TappedEventArgs e)
	{
		base.OnTapped(e);
		if (e is not { Handled: false, Pointer.Type: PointerType.Touch, Source: Visual source } ||
			State.Description is not { } description || source.FindAncestorOfType<Button>(includeSelf: true) is not null)
		{
			return;
		}

		Flyout explanation = new()
		{
			Content = new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap, MaxWidth = 260 }
		};
		explanation.ShowAt(this);
		e.Handled = true;
	}
}
