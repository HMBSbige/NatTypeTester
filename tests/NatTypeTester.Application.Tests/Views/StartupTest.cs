using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FluentIcons.Avalonia;
using FluentIcons.Common;
using NatTypeTester.Domain.Shared.Localization;
using NatTypeTester.Views.Controls;
using NatTypeTester.Views.Services;
using NatTypeTester.Views.Views;
using ReactiveUI.Primitives;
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
			CultureInfo english = CultureInfo.GetCultureInfo("en");
			using NatTypeTesterLanguageScope scope = new(english, english);
			ResultRow row = window.GetVisualDescendants().OfType<ResultRow>().Single(static row => row.CommandParameter is StunTestType.Mapping);
			Button run = row.GetVisualDescendants().OfType<Button>().Single();
			FluentIcon icon = await Assert.That(run.Content as FluentIcon).IsNotNull();
			await Assert.That(icon.Icon).IsEqualTo(Icon.Play);
			Click(window, run);
			await Assert.That(icon.Icon).IsEqualTo(Icon.ArrowClockwise);

			SelectableTextBlock value = row.GetVisualDescendants().OfType<SelectableTextBlock>().Single();
			await Assert.That(value.Text).IsEqualTo("Endpoint-Independent");
			await Assert.That(AutomationProperties.GetHelpText(value)).IsEqualTo(NatTypeTesterLanguage.Current.MappingIndependentDescription);
			CultureInfo chinese = CultureInfo.GetCultureInfo("zh-Hans");
			NatTypeTesterLanguage.SetCurrent(chinese, chinese);
			window.UpdateLayout();
			string hint = NatTypeTesterLanguage.Current.MappingIndependentDescription;
			await Assert.That(AutomationProperties.GetHelpText(value)).IsEqualTo(hint);
			await Assert.That(row.GetVisualDescendants().OfType<Control>()).Contains(control => Equals(ToolTip.GetTip(control), hint));
			await Assert.That(row.GetVisualDescendants().OfType<TextBlock>()).DoesNotContain(text => text.Text == hint);

			Point point = CenterInWindow(value, window);
			IHeadlessTouchPointer touch = window.TouchBegin(point);
			window.TouchEnd(touch, point);
			window.UpdateLayout();
			await Assert.That(window.GetVisualDescendants().OfType<TextBlock>()).Contains(text => text.Text == hint);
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
		await InWindowAsync(async (window, _) =>
		{
			Click(window, GetRunButton(window));
			TestResultsView results = window.GetVisualDescendants().OfType<TestResultsView>().Single();
			Button toggle = results.AddressVisibility;

			string?[] GetVisibleValues()
			{
				return [.. results.GetVisualDescendants().OfType<SelectableTextBlock>().Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text)];
			}

			await Assert.That(toggle.IsEffectivelyVisible).IsTrue();
			FluentIcon visibility = await Assert.That(toggle.Content as FluentIcon).IsNotNull();
			await Assert.That(visibility.Icon).IsEqualTo(Icon.Eye);
			await Assert.That(GetVisibleValues()).Contains("••••••••:51234").And.Contains("••••••••:62001");

			IClipboard clipboard = await Assert.That(window.Clipboard).IsNotNull();
			async Task<FluentIcon> CheckCopyAsync(string action, string expected)
			{
				Button copy = GetCopyButton(window, action);
				FluentIcon icon = await Assert.That(copy.Content as FluentIcon).IsNotNull();
				Task<Icon> feedback = icon.GetObservable(FluentIcon.IconProperty).Skip(1).FirstAsync(cancellationToken);
				Click(window, copy);
				await Assert.That(await feedback).IsEqualTo(Icon.Checkmark);
				await Assert.That(await clipboard.TryGetTextAsync()).IsEqualTo(expected);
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
			await Assert.That(visibility.Icon).IsEqualTo(Icon.EyeOff);
			await Assert.That(GetVisibleValues()).Contains("192.0.2.1:51234").And.Contains("[2001:db8::1]:62001");
			Click(window, toggle);
			await Assert.That(visibility.Icon).IsEqualTo(Icon.Eye);
			await Assert.That(GetVisibleValues()).Contains("••••••••:51234").And.Contains("••••••••:62001");
		}, cancellationToken);
	}

	[Test]
	public async Task OnlyCurrentCopyFailureShowsNotificationAsync(CancellationToken cancellationToken)
	{
		TaskCompletionSource<bool> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
		IClipboardServiceMock clipboard = IClipboardService.Mock();
		clipboard.TrySetTextAsync("192.0.2.1:51234").Returns(() => pending.Task);
		clipboard.TrySetTextAsync("[2001:db8::1]:62001").Returns(false);

		await InWindowAsync(async (window, model) =>
		{
			Click(window, GetRunButton(window));
			Click(window, GetCopyButton(window, NatTypeTesterLanguage.Current.CopyLocalEnd));
			clipboard.TrySetTextAsync("192.0.2.1:51234").WasCalled(Times.Once);

			Task<bool> currentCopy = model.CopyEndPointCommand.FirstAsync(cancellationToken);
			Click(window, GetCopyButton(window, NatTypeTesterLanguage.Current.CopyPublicEnd));
			await currentCopy;
			NotificationCard error = await Assert.That(window.GetVisualDescendants().OfType<NotificationCard>()).HasSingleItem();
			await Assert.That(error.NotificationType).IsEqualTo(NotificationType.Error);

			Task<bool> previousCopy = model.CopyEndPointCommand.FirstAsync(cancellationToken);
			pending.SetResult(false);
			await previousCopy;
			await Assert.That(window.GetVisualDescendants().OfType<NotificationCard>()).HasSingleItem().Item.IsSameReferenceAs(error);
		}, cancellationToken, services => services.AddSingleton<IClipboardService>(clipboard));
	}

	private static Button GetCopyButton(Window window, string name)
	{
		return window.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == name);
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

	private async Task InWindowAsync(Func<Window, MainWindowViewModel, Task> test, CancellationToken cancellationToken, Action<IServiceCollection>? configure = null)
	{
		await session.DispatchAsync(async () =>
		{
			IRfc5780AppServiceMock service = IRfc5780AppService.Mock();
			service.TestAsync(AnyArgs()).Returns(new NatBehaviorResult
			{
				BindingTestResult = BindingTestResult.Success,
				MappingBehavior = MappingBehavior.EndpointIndependent,
				LocalEndPoint = IPEndPoint.Parse("192.0.2.1:51234"),
				PublicEndPoint = IPEndPoint.Parse("[2001:db8::1]:62001")
			});
			IServiceCollection services = new ServiceCollection()
				.AddSingleton<IRfc5780AppService>(service)
				.AddSingleton<IUpdateAppService>(IUpdateAppService.Mock())
				.AddSingleton<IAppConfigWriter>(new FakeConfigManager(new AppConfig { Language = "en" }))
				.AddSingleton<ILanguageService>(ILanguageService.Mock());
			configure?.Invoke(services);
			using ServiceProvider provider = services.AddViews().BuildServiceProvider();
			MainWindowViewModel model = provider.GetRequiredService<MainWindowViewModel>();
			Window window = provider.GetRequiredService<ApplicationShell>().Register(new MainWindow(), model);
			try
			{
				window.Show();
				await model.Settings.WhenChanged(static settings => settings.IsInitialized).Where(static ready => ready).FirstAsync(cancellationToken);
				window.UpdateLayout();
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
