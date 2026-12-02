using Avalonia.Controls.Primitives;
using System.Windows.Input;

namespace NatTypeTester.Views.Controls;

public sealed partial class TestActionBar : TemplatedControl
{
	[GeneratedStyledProperty]
	public partial ICommand? Command { get; set; }

	[GeneratedStyledProperty]
	public partial object? CommandParameter { get; set; }

	[GeneratedStyledProperty]
	public partial ICommand? CancelCommand { get; set; }

	[GeneratedStyledProperty]
	public partial bool IsTesting { get; set; }
}
