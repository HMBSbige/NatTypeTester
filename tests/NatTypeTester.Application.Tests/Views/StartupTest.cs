using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NatTypeTester.Domain.Shared.Localization;
using NatTypeTester.Views.Controls;
using NatTypeTester.Views.Infrastructure;
using NatTypeTester.Views.Services;
using NatTypeTester.Views.Views;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Concurrency;
using Splat;
using System.Net;

namespace NatTypeTester.Application.Tests.Views;

[NotInParallel]
public sealed class StartupTest
{
	[Test]
	public async Task ProtocolTermsUseLocalizedHintsAsync(CancellationToken cancellationToken)
	{
		await InWindowAsync(static async (window, _) =>
		{
			CultureInfo chinese = CultureInfo.GetCultureInfo("zh-Hans");
			using NatTypeTesterLanguageScope scope = new(chinese, chinese);
			ResultRow row = new() { Header = NatTypeTesterLanguage.Current.MappingBehavior, Value = MappingBehavior.EndpointIndependent };
			window.Content = row;
			window.UpdateLayout();

			await Assert.That(row.ValueText).IsEqualTo("Endpoint-Independent");
			string hint = NatTypeTesterLanguage.Current.MappingIndependentDescription;
			await Assert.That(row.GetVisualDescendants().OfType<Control>().Any(control => Equals(ToolTip.GetTip(control), hint))).IsTrue();
			await Assert.That(row.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == hint)).IsFalse();

			SelectableTextBlock value = row.GetVisualDescendants().OfType<SelectableTextBlock>().Single();
			Point point = value.TranslatePoint(new Rect(value.Bounds.Size).Center, window) ?? throw new InvalidOperationException();
			IHeadlessTouchPointer touch = window.TouchBegin(point);
			window.TouchEnd(touch, point);
			window.UpdateLayout();
			await Assert.That(window.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == hint)).IsTrue();
		}, cancellationToken);
	}

	[Test]
	public async Task TestModeSwitchesWarningAndCommandTogetherAsync(CancellationToken cancellationToken)
	{
		await InWindowAsync(static async (window, model) =>
		{
			Border warning = window.GetVisualDescendants().OfType<Border>().Single(static border => border.Classes.Contains("warningBanner"));
			Button run = window.GetVisualDescendants().OfType<Button>().Single(static button => button.CommandParameter is StunTestType.Combining);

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
		await InWindowAsync(async (window, model) =>
		{
			await model.ActiveTest.TestCommand.Execute(StunTestType.Combining).ToTask(cancellationToken);
			TestResultsView results = window.GetVisualDescendants().OfType<TestResultsView>().Single();
			Button toggle = results.AddressVisibility;

			string?[] GetVisibleValues()
			{
				return [.. results.GetVisualDescendants().OfType<SelectableTextBlock>().Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text)];
			}

			await Assert.That(toggle.IsEffectivelyVisible).IsTrue();
			await Assert.That(GetVisibleValues()).Contains("••••••••:51234").And.Contains("••••••••:62001");

			IClipboard clipboard = await Assert.That(window.Clipboard).IsNotNull();
			async Task CheckCopyAsync(string action, string expected)
			{
				Button copy = results.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == action);
				copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
				await Assert.That(await clipboard.TryGetTextAsync()).IsEqualTo(expected);
			}

			await CheckCopyAsync(NatTypeTesterLanguage.Current.CopyLocalEnd, "192.0.2.1:51234");
			await CheckCopyAsync(NatTypeTesterLanguage.Current.CopyPublicEnd, "[2001:db8::1]:62001");

			toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
			await Assert.That(GetVisibleValues()).Contains("192.0.2.1:51234").And.Contains("[2001:db8::1]:62001");
			toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
			await Assert.That(GetVisibleValues()).Contains("••••••••:51234").And.Contains("••••••••:62001");
		}, cancellationToken);
	}

	private static async Task InWindowAsync(Func<Window, MainWindowViewModel, Task> test, CancellationToken cancellationToken)
	{
		IDependencyResolver locator = AppLocator.GetLocator();
		ISequencer mainThreadScheduler = RxSchedulers.MainThreadScheduler;

		try
		{
			await using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(StartupTest), AvaloniaTestIsolationLevel.PerTest);

			await session.Dispatch(async () =>
			{
				RxSchedulers.MainThreadScheduler = AvaloniaScheduler.For(Dispatcher.UIThread);
				IRfc5780AppServiceMock service = IRfc5780AppService.Mock();
				service.TestAsync(AnyArgs()).Returns(new NatBehaviorResult
				{
					BindingTestResult = BindingTestResult.Success,
					LocalEndPoint = IPEndPoint.Parse("192.0.2.1:51234"),
					PublicEndPoint = IPEndPoint.Parse("[2001:db8::1]:62001")
				});
				using ServiceProvider provider = new ServiceCollection().AddSingleton<IRfc5780AppService>(service).AddViews().BuildServiceProvider();
				Window window = provider.GetRequiredService<ApplicationShell>().CreateMainWindow();
				try
				{
					window.Show();
					await test(window, provider.GetRequiredService<MainWindowViewModel>());
					return true;
				}
				finally
				{
					window.Close();
				}
			}, cancellationToken);
		}
		finally
		{
			RxSchedulers.MainThreadScheduler = mainThreadScheduler;
			AppLocator.SetLocator(locator);
		}
	}

	// HeadlessUnitTestSession 按名称反射查找这个方法
	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder.Configure<App>()
			.UseHeadless(new AvaloniaHeadlessPlatformOptions())
			.UseNatTypeTesterApp();
	}
}
