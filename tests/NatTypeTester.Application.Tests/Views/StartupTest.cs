using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FluentIcons.Avalonia;
using FluentIcons.Common;
using NatTypeTester.Application.Contracts.Settings;
using NatTypeTester.Domain.Shared.Localization;
using NatTypeTester.Views.Controls;
using NatTypeTester.Views.Services;
using NatTypeTester.Views.Views;
using System.Net;

namespace NatTypeTester.Application.Tests.Views;

[NotInParallel]
[ClassDataSource<HeadlessSession>(Shared = SharedType.PerTestSession)]
public sealed class StartupTest(HeadlessSession session)
{
	[Test]
	public async Task ProtocolTermsUseLocalizedHintsAsync(CancellationToken cancellationToken)
	{
		await InWindowAsync(static async (window, _) =>
		{
			CultureInfo chinese = CultureInfo.GetCultureInfo("zh-Hans");
			using NatTypeTesterLanguageScope scope = new(chinese, chinese);
			ResultRow row = new()
			{
				Header = NatTypeTesterLanguage.Current.MappingBehavior,
				CurrentTestType = StunTestType.Combining,
				CommandParameter = StunTestType.Mapping,
				Value = MappingBehavior.EndpointIndependent
			};
			window.Content = row;
			window.UpdateLayout();

			await Assert.That(row.ValueText).IsEqualTo("Endpoint-Independent");
			string hint = NatTypeTesterLanguage.Current.MappingIndependentDescription;
			await Assert.That(row.GetVisualDescendants().OfType<Control>().Any(control => Equals(ToolTip.GetTip(control), hint))).IsTrue();
			await Assert.That(row.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == hint)).IsFalse();

			SelectableTextBlock value = row.GetVisualDescendants().OfType<SelectableTextBlock>().Single();
			Point point = CenterInWindow(value, window);
			IHeadlessTouchPointer touch = window.TouchBegin(point);
			window.TouchEnd(touch, point);
			window.UpdateLayout();
			await Assert.That(window.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == hint)).IsTrue();
		}, cancellationToken);
	}

	[Test]
	public async Task BackRequestOnlyClosesSettingsAsync(CancellationToken cancellationToken)
	{
		await InWindowAsync(static async (window, model) =>
		{
			MainView main = window.GetVisualDescendants().OfType<MainView>().Single();
			Click(window, main.SettingsButton);
			await Assert.That(model.IsSettingsOpen).IsTrue();

			RoutedEventArgs back = new(TopLevel.BackRequestedEvent);
			window.RaiseEvent(back);
			await Assert.That(back.Handled).IsTrue();
			await Assert.That(model.IsSettingsOpen).IsFalse();

			RoutedEventArgs next = new(TopLevel.BackRequestedEvent);
			window.RaiseEvent(next);
			await Assert.That(next.Handled).IsFalse();
		}, cancellationToken);
	}

	[Test]
	public async Task TestModeSwitchesWarningAndCommandTogetherAsync(CancellationToken cancellationToken)
	{
		await InWindowAsync(static async (window, model) =>
		{
			Border warning = window.GetVisualDescendants().OfType<Border>().Single(static border => border.Classes.Contains("warningBanner"));
			Button run = GetRunButton(window);

			await Assert.That(warning.IsEffectivelyVisible).IsFalse();
			await Assert.That(run.Command).IsSameReferenceAs(model.RFC5780.TestCommand);
			model.IsLegacy = true;
			await Assert.That(warning.IsEffectivelyVisible).IsTrue();
			await Assert.That(run.Command).IsSameReferenceAs(model.RFC3489.TestCommand);
			model.IsLegacy = false;
			await Assert.That(warning.IsEffectivelyVisible).IsFalse();
			await Assert.That(run.Command).IsSameReferenceAs(model.RFC5780.TestCommand);
		}, cancellationToken);
	}

	[Test]
	public async Task AddressesShareVisibilityButCopyFullEndPointsAsync(CancellationToken cancellationToken)
	{
		await InWindowAsync(static async (window, _) =>
		{
			Click(window, GetRunButton(window));
			TestResultsView results = window.GetVisualDescendants().OfType<TestResultsView>().Single();
			Button toggle = results.AddressVisibility;

			string?[] GetVisibleValues()
			{
				return [.. results.GetVisualDescendants().OfType<SelectableTextBlock>().Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text)];
			}

			await Assert.That(toggle.IsEffectivelyVisible).IsTrue();
			await Assert.That(GetVisibleValues()).Contains("••••••••:51234").And.Contains("••••••••:62001");

			IClipboard clipboard = await Assert.That(window.Clipboard).IsNotNull();
			async Task<FluentIcon> CheckCopyAsync(string action, string expected)
			{
				Button copy = results.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == action);
				Click(window, copy);
				await Assert.That(await clipboard.TryGetTextAsync()).IsEqualTo(expected);
				FluentIcon icon = await Assert.That(copy.Content as FluentIcon).IsNotNull();
				await Assert.That(icon.Icon).IsEqualTo(Icon.Checkmark);
				return icon;
			}

			try
			{
				FluentIcon local = await CheckCopyAsync(NatTypeTesterLanguage.Current.CopyLocalEnd, "192.0.2.1:51234");
				await CheckCopyAsync(NatTypeTesterLanguage.Current.CopyPublicEnd, "[2001:db8::1]:62001");
				await Assert.That(local.Icon).IsEqualTo(Icon.Copy);
			}
			finally
			{
				await clipboard.ClearAsync();
			}

			Click(window, toggle);
			await Assert.That(GetVisibleValues()).Contains("192.0.2.1:51234").And.Contains("[2001:db8::1]:62001");
			Click(window, toggle);
			await Assert.That(GetVisibleValues()).Contains("••••••••:51234").And.Contains("••••••••:62001");
		}, cancellationToken);
	}

	private static Button GetRunButton(Window window)
	{
		return window.GetVisualDescendants().OfType<Button>().Single(static button => button.CommandParameter is StunTestType.Combining);
	}

	private static Point CenterInWindow(Control control, Window window)
	{
		return control.TranslatePoint(new Rect(control.Bounds.Size).Center, window) ?? throw new InvalidOperationException();
	}

	private static void Click(Window window, Button button)
	{
		window.UpdateLayout();
		Point point = CenterInWindow(button, window);
		window.MouseDown(point, MouseButton.Left);
		window.MouseUp(point, MouseButton.Left);
	}

	private async Task InWindowAsync(Func<Window, MainWindowViewModel, Task> test, CancellationToken cancellationToken)
	{
		await session.DispatchAsync(async () =>
		{
			IRfc5780AppServiceMock service = IRfc5780AppService.Mock();
			service.TestAsync(AnyArgs()).Returns(new NatBehaviorResult
			{
				BindingTestResult = BindingTestResult.Success,
				LocalEndPoint = IPEndPoint.Parse("192.0.2.1:51234"),
				PublicEndPoint = IPEndPoint.Parse("[2001:db8::1]:62001")
			});
			using ServiceProvider provider = new ServiceCollection()
				.AddSingleton<IRfc5780AppService>(service)
				.AddSingleton<IAppConfigWriter>(new FakeConfigManager(new AppConfig { Language = "en" }))
				.AddSingleton<ILanguageService>(ILanguageService.Mock())
				.AddViews()
				.BuildServiceProvider();
			MainWindowViewModel model = provider.GetRequiredService<MainWindowViewModel>();
			model.Settings.ApplySettings(await provider.GetRequiredService<ISettingsAppService>().GetAsync(cancellationToken));
			Window window = provider.GetRequiredService<ApplicationShell>().CreateMainWindow();
			try
			{
				window.Show();
				await test(window, model);
				return true;
			}
			finally
			{
				window.Close();
			}
		}, cancellationToken);
	}
}
