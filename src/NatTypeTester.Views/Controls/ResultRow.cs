using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using DotNetCampus.Localizations;
using FluentIcons.Common;
using NatTypeTester.Application.Contracts.Stun;
using NatTypeTester.Domain.Shared.Stun;
using System.Windows.Input;

namespace NatTypeTester.Views.Controls;

public sealed partial class ResultRow : TemplatedControl
{
	[GeneratedStyledProperty]
	public partial Icon Icon { get; set; }

	[GeneratedStyledProperty]
	public partial string? Header { get; set; }

	[GeneratedStyledProperty]
	public partial object? Value { get; set; }

	[GeneratedStyledProperty]
	public partial BindingTestResult? BindingFailure { get; set; }

	[GeneratedDirectProperty]
	public partial string ValueText { get; private set; } = "—";

	[GeneratedDirectProperty]
	public partial string? Description { get; private set; }

	[GeneratedDirectProperty]
	public partial Icon ActionIcon { get; private set; } = Icon.Play;

	[GeneratedStyledProperty]
	public partial StunTestType? CurrentTestType { get; set; }

	[GeneratedStyledProperty]
	public partial ICommand? Command { get; set; }

	[GeneratedStyledProperty]
	public partial StunTestType? CommandParameter { get; set; }

	// 单项测试按钮只有图标，提示和读屏名称都用它
	[GeneratedStyledProperty]
	public partial string? CommandName { get; set; }

	protected override void OnTapped(TappedEventArgs e)
	{
		base.OnTapped(e);
		if (e is not { Handled: false, Pointer.Type: PointerType.Touch, Source: Visual source } ||
			Description is null || source.FindAncestorOfType<Button>(includeSelf: true) is not null)
		{
			return;
		}

		Flyout explanation = new()
		{
			Content = new TextBlock { Text = Description, TextWrapping = TextWrapping.Wrap, MaxWidth = 260 }
		};
		explanation.ShowAt(this);
		e.Handled = true;
	}

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		NatTypeTesterLanguage.CurrentChanged += OnLanguageChanged;
		ApplyValue();
	}

	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		NatTypeTesterLanguage.CurrentChanged -= OnLanguageChanged;
		base.OnDetachedFromVisualTree(e);
	}

	private void OnLanguageChanged(object? sender, EventArgs e)
	{
		ApplyValue();
	}

	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		base.OnPropertyChanged(change);

		if (change.Property == ValueProperty || change.Property == BindingFailureProperty || change.Property == CurrentTestTypeProperty || change.Property == CommandParameterProperty)
		{
			ApplyValue();
		}
	}

	private void ApplyValue()
	{
		(string Text, string Description)? result = GetResult(BindingFailure ?? Value);
		bool testing = CurrentTestType switch
		{
			null => false,
			StunTestType.Combining => result is null,
			_ => CurrentTestType == CommandParameter
		};
		ValueText = testing ? NatTypeTesterLanguage.Current.Testing : result?.Text ?? "—";
		Description = testing ? null : result?.Description;
		ActionIcon = result is null ? Icon.Play : Icon.ArrowClockwise;
	}

	private static (string Text, string Description)? GetResult(object? value)
	{
		const string endpointIndependent = "Endpoint-Independent";
		const string addressDependent = "Address-Dependent";
		const string addressAndPortDependent = "Address and Port-Dependent";

		ILocalizedValues language = NatTypeTesterLanguage.Current;
		return value switch
		{
			BindingTestResult.UnsupportedServer or MappingBehavior.UnsupportedServer or FilteringBehavior.UnsupportedServer or NatType.UnsupportedServer => (language.UnsupportedServer, language.UnsupportedDescription),
			BindingTestResult.Success => (language.TestSuccess, language.BindingSuccessDescription),
			BindingTestResult.Fail => (language.TestFailed, language.BindingFailedDescription),
			MappingBehavior.Fail => (language.TestFailed, language.MappingFailedDescription),
			MappingBehavior.Direct => ("Direct", language.DirectDescription),
			MappingBehavior.EndpointIndependent => (endpointIndependent, language.MappingIndependentDescription),
			MappingBehavior.AddressDependent => (addressDependent, language.MappingAddressDescription),
			MappingBehavior.AddressAndPortDependent => (addressAndPortDependent, language.MappingPortDescription),
			FilteringBehavior.EndpointIndependent => (endpointIndependent, language.FilteringIndependentDescription),
			FilteringBehavior.AddressDependent => (addressDependent, language.FilteringAddressDescription),
			FilteringBehavior.AddressAndPortDependent => (addressAndPortDependent, language.FilteringPortDescription),
			NatType.UdpBlocked => ("UDP Blocked", language.BindingFailedDescription),
			NatType.OpenInternet => ("Open Internet", language.LegacyDescription),
			NatType.SymmetricUdpFirewall => ("Symmetric UDP Firewall", language.LegacyDescription),
			NatType.FullCone => ("Full Cone", language.LegacyDescription),
			NatType.RestrictedCone => ("Restricted Cone", language.LegacyDescription),
			NatType.PortRestrictedCone => ("Port-Restricted Cone", language.LegacyDescription),
			NatType.Symmetric => ("Symmetric", language.LegacyDescription),
			_ => null
		};
	}
}
