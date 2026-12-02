using Avalonia.Controls.Metadata;

namespace NatTypeTester.Views.Controls;

[PseudoClasses(":labeled")]
public sealed partial class SettingRow : ContentControl
{
	[GeneratedStyledProperty]
	public partial string? Header { get; set; }

	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		base.OnPropertyChanged(change);

		if (change.Property == HeaderProperty)
		{
			PseudoClasses.Set(":labeled", !string.IsNullOrEmpty(Header));
		}
	}
}
