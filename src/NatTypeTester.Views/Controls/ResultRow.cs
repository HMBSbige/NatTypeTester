using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using NatTypeTester.Domain.Shared.Stun;
using System.Windows.Input;

namespace NatTypeTester.Views.Controls;

[PseudoClasses(":untested", ":success", ":caution", ":critical")]
public sealed partial class ResultRow : TemplatedControl
{
	private const string Placeholder = "—";

	[GeneratedStyledProperty]
	public partial string? Header { get; set; }

	[GeneratedStyledProperty]
	public partial object? Value { get; set; }

	[GeneratedDirectProperty]
	public partial string ValueText { get; private set; } = Placeholder;

	[GeneratedStyledProperty]
	public partial ICommand? Command { get; set; }

	[GeneratedStyledProperty]
	public partial object? CommandParameter { get; set; }

	// 单项测试按钮只有图标，提示和读屏名称都用它
	[GeneratedStyledProperty]
	public partial string? CommandName { get; set; }

	public ResultRow()
	{
		// 绑定给出的初始值和默认值一样是 null 时不会触发属性变更
		ApplyValue();
	}

	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		base.OnPropertyChanged(change);

		if (change.Property == ValueProperty)
		{
			ApplyValue();
		}
	}

	private void ApplyValue()
	{
		ResultKind kind = Classify(Value);
		ValueText = kind is ResultKind.Untested ? Placeholder : Value?.ToString() ?? Placeholder;
		PseudoClasses.Set(":untested", kind is ResultKind.Untested);
		PseudoClasses.Set(":success", kind is ResultKind.Success);
		PseudoClasses.Set(":caution", kind is ResultKind.Caution);
		PseudoClasses.Set(":critical", kind is ResultKind.Critical);
	}

	// 颜色只表示这一项测试本身的结论：测出了结果、服务器不支持、测试失败；不评价 NAT 的好坏
	private static ResultKind Classify(object? value)
	{
		return value switch
		{
			null or "" or BindingTestResult.Unknown or MappingBehavior.Unknown or FilteringBehavior.Unknown or FilteringBehavior.None or NatType.Unknown => ResultKind.Untested,
			BindingTestResult.UnsupportedServer or MappingBehavior.UnsupportedServer or FilteringBehavior.UnsupportedServer or NatType.UnsupportedServer => ResultKind.Caution,
			BindingTestResult.Fail or MappingBehavior.Fail or NatType.UdpBlocked => ResultKind.Critical,
			BindingTestResult or MappingBehavior or FilteringBehavior or NatType => ResultKind.Success,
			_ => ResultKind.Plain
		};
	}

	private enum ResultKind
	{
		Untested,
		Plain,
		Success,
		Caution,
		Critical
	}
}
