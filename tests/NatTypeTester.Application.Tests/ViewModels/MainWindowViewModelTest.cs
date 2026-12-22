using NatTypeTester.Application.Contracts.Settings;
using NatTypeTester.Domain.Shared.Localization;
using NatTypeTester.ViewModels.Stun;
using ReactiveUI.Primitives;
using System.Net;

namespace NatTypeTester.Application.Tests.ViewModels;

public sealed class MainWindowViewModelTest
{
	[Test]
	public async Task SwitchingModesKeepsInputsSeparateFromActualEndPointsAsync(CancellationToken cancellationToken)
	{
		IPEndPoint local = new(IPAddress.Loopback, 51234);
		IRfc5780AppServiceMock modern = IRfc5780AppService.Mock();
		modern.TestAsync(AnyArgs()).Returns(new NatBehaviorResult { BindingTestResult = BindingTestResult.Success, LocalEndPoint = local });
		IRfc3489AppServiceMock classic = IRfc3489AppService.Mock();
		classic.TestAsync(AnyArgs()).Returns(new ClassicNatResult { NatType = NatType.UdpBlocked, LocalEndPoint = local });
		using ServiceProvider provider = CreateProvider(modern, classic);
		MainWindowViewModel main = provider.GetRequiredService<MainWindowViewModel>();

		main.ActiveTest.LocalEnd = "127.0.0.1:0";
		await main.ActiveTest.TestCommand.Execute(StunTestType.Combining).ToTask(cancellationToken);
		await Assert.That(main.ActiveTest.LocalEnd).IsEqualTo("127.0.0.1:0");
		await Assert.That(main.ActiveTest.LocalEndPoint).IsEqualTo(local);
		await Assert.That(main.ActiveTest.HasIssues).IsFalse();

		main.IsLegacy = true;
		await Assert.That(main.ActiveTest.HasResult).IsFalse();
		await main.ActiveTest.TestCommand.Execute(StunTestType.Combining).ToTask(cancellationToken);
		await Assert.That(main.ActiveTest.LocalEnd).IsNull();
		await Assert.That(main.ActiveTest.LocalEndPoint).IsEqualTo(local);
		await Assert.That(main.ActiveTest.HasIssues).IsTrue();

		main.OpenSettings();
		await Assert.That(main.TryGoBack()).IsTrue();
		await Assert.That(main.TryGoBack()).IsFalse();
		await Assert.That(main.ActiveTest).IsSameReferenceAs(main.RFC3489);

		main.IsLegacy = false;
		await Assert.That(main.ActiveTest.LocalEnd).IsEqualTo("127.0.0.1:0");
		await Assert.That(main.ActiveTest.HasResult).IsTrue();
		main.Settings.StunServer.CurrentStunServer = "other.example.com";
		await Assert.That(main.RFC5780.HasResult).IsFalse();
		await Assert.That(main.RFC3489.HasResult).IsFalse();
	}

	[Test]
	public async Task CancelledTestDoesNotTurnProgressIntoACompletedResultAsync(CancellationToken cancellationToken)
	{
		TaskCompletionSource<NatBehaviorResult> response = new(TaskCreationOptions.RunContinuationsAsynchronously);
		IRfc5780AppServiceMock service = IRfc5780AppService.Mock();
		Arg<IProgress<NatBehaviorResult>?> progressArg = Any();
		service.TestAsync(Any(), Any(), Any(), progressArg, Any()).Returns(() => response.Task);
		using ServiceProvider provider = CreateProvider(service, IRfc3489AppService.Mock());
		RFC5780ViewModel test = provider.GetRequiredService<RFC5780ViewModel>();
		Task<Exception> notification = test.TestCommand.ThrownExceptions.FirstAsync(cancellationToken);
		Task pending = test.TestCommand.Execute(StunTestType.Combining).ToTask(cancellationToken);

		await Assert.That(test.IsTesting).IsTrue();
		await Assert.That(test.CurrentTestType).IsEqualTo(StunTestType.Combining);
		IProgress<NatBehaviorResult> progress = await Assert.That(progressArg.Values.Single()).IsNotNull();
		NatBehaviorResult binding = new() { BindingTestResult = BindingTestResult.Success };
		Task<ResultRowState> reported = test.WhenChanged(static viewModel => viewModel.BindingRow).Skip(1).FirstAsync(cancellationToken);
		progress.Report(binding);
		await Assert.That((await reported).Text).IsEqualTo(NatTypeTesterLanguage.Current.TestSuccess);
		await Assert.That(test.MappingRow.Text).IsEqualTo(NatTypeTesterLanguage.Current.Testing);

		await test.CancelTestCommand.Execute().ToTask(cancellationToken);
		response.SetResult(binding);
		OperationCanceledException? canceled = await Assert.ThrowsAsync<OperationCanceledException>(() => pending);
		await Assert.That(await notification).IsSameReferenceAs(canceled);
		await Assert.That(test.IsTesting).IsFalse();
		await Assert.That(test.HasResult).IsFalse();
		await Assert.That(test.BindingRow.HasResult).IsFalse();
	}

	[Test]
	public async Task ConnectionChangesInvalidateOnlyAffectedResultsAsync(CancellationToken cancellationToken)
	{
		IRfc5780AppServiceMock service = IRfc5780AppService.Mock();
		service.TestAsync(AnyArgs()).Returns(new NatBehaviorResult { BindingTestResult = BindingTestResult.Success });
		using ServiceProvider provider = CreateProvider(service, IRfc3489AppService.Mock());
		MainWindowViewModel main = provider.GetRequiredService<MainWindowViewModel>();
		RFC5780ViewModel test = main.RFC5780;

		test.TransportType = TransportType.Tls;
		await test.TestCommand.Execute(StunTestType.Binding).ToTask(cancellationToken);
		test.TransportType = TransportType.Udp;
		await test.TestCommand.Execute(StunTestType.Binding).ToTask(cancellationToken);
		main.Settings.Connection.ProxyServer = "localhost:1080";
		main.Settings.Connection.SkipCertificateValidation = true;
		await Assert.That(test.HasResult).IsTrue();
		test.TransportType = TransportType.Tls;
		await Assert.That(test.HasResult).IsFalse();
		test.TransportType = TransportType.Udp;
		await Assert.That(test.HasResult).IsTrue();
		main.Settings.Connection.ProxyType = ProxyType.Socks5;
		await Assert.That(test.HasResult).IsFalse();
		await test.TestCommand.Execute(StunTestType.Binding).ToTask(cancellationToken);
		main.Settings.Connection.ProxyPassword = "unused";
		await Assert.That(test.HasResult).IsTrue();
		main.Settings.Connection.ProxyUser = "user";
		await Assert.That(test.HasResult).IsFalse();
	}

	[Test]
	public async Task FailedPrerequisiteBelongsToTheRequestedRowAsync(CancellationToken cancellationToken)
	{
		IRfc5780AppServiceMock service = IRfc5780AppService.Mock();
		service.TestAsync(Any(), TransportType.Udp, StunTestType.Mapping, Any(), Any()).Returns(new NatBehaviorResult { BindingTestResult = BindingTestResult.Fail });
		service.TestAsync(Any(), TransportType.Udp, StunTestType.Binding, Any(), Any()).Returns(new NatBehaviorResult { BindingTestResult = BindingTestResult.Success });
		using ServiceProvider provider = CreateProvider(service, IRfc3489AppService.Mock());
		RFC5780ViewModel test = provider.GetRequiredService<RFC5780ViewModel>();

		await test.TestCommand.Execute(StunTestType.Mapping).ToTask(cancellationToken);
		await test.TestCommand.Execute(StunTestType.Binding).ToTask(cancellationToken);
		await Assert.That(test.BindingRow.Text).IsEqualTo(NatTypeTesterLanguage.Current.TestSuccess);
		await Assert.That(test.MappingRow.Description).IsEqualTo(NatTypeTesterLanguage.Current.BindingFailedDescription);
		await Assert.That(test.FilteringRow.HasResult).IsFalse();
		await Assert.That(test.HasIssues).IsTrue();
	}

	[Test]
	public async Task SingleTestsUpdateOnlyTheirRowAndCurrentTransportAsync(CancellationToken cancellationToken)
	{
		NatBehaviorResult first = new()
		{
			BindingTestResult = BindingTestResult.Success,
			MappingBehavior = MappingBehavior.Direct,
			FilteringBehavior = FilteringBehavior.AddressDependent,
			LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 51001)
		};
		NatBehaviorResult second = new() { MappingBehavior = MappingBehavior.Fail, LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 51002) };
		IRfc5780AppServiceMock service = IRfc5780AppService.Mock();
		service.TestAsync(Any(), TransportType.Udp, StunTestType.Combining, Any(), Any()).Returns(first);
		service.TestAsync(Any(), TransportType.Udp, StunTestType.Mapping, Any(), Any()).Returns(second);
		using ServiceProvider provider = CreateProvider(service, IRfc3489AppService.Mock());
		RFC5780ViewModel test = provider.GetRequiredService<RFC5780ViewModel>();

		await test.TestCommand.Execute(StunTestType.Combining).ToTask(cancellationToken);
		await test.TestCommand.Execute(StunTestType.Mapping).ToTask(cancellationToken);
		test.TransportType = TransportType.Tcp;
		await Assert.That(test.HasResult).IsFalse();
		await Assert.That(test.LocalEndPoint).IsNull();
		await Assert.That(test.IsFilteringSupported).IsFalse();

		test.TransportType = TransportType.Udp;
		await Assert.That(test.HasIssues).IsTrue();
		await Assert.That(test.LocalEndPoint).IsEqualTo(second.LocalEndPoint);
		await Assert.That(test.BindingRow.Text).IsEqualTo(NatTypeTesterLanguage.Current.TestSuccess);
		await Assert.That(test.MappingRow.Description).IsEqualTo(NatTypeTesterLanguage.Current.MappingFailedDescription);
		await Assert.That(test.FilteringRow.Text).IsEqualTo("Address-Dependent");

		test.LocalEnd = "127.0.0.1:0";
		await Assert.That(test.HasResult).IsFalse();
		await Assert.That(test.LocalEndPoint).IsNull();
	}

	private static ServiceProvider CreateProvider(IRfc5780AppService modern, IRfc3489AppService classic)
	{
		return new ServiceCollection()
			.AddViewModels()
			.AddSingleton(modern)
			.AddSingleton(classic)
			.AddSingleton<ISettingsAppService>(new SettingsAppService(new FakeConfigManager()))
			.AddSingleton<ILocalEndPointService>(ILocalEndPointService.Mock())
			.AddSingleton<IStunServerListAppService>(IStunServerListAppService.Mock())
			.AddSingleton<IUpdateAppService>(IUpdateAppService.Mock())
			.AddSingleton<ILauncherService>(ILauncherService.Mock())
			.AddSingleton<IClipboardService>(IClipboardService.Mock())
			.AddSingleton<ILanguageService>(ILanguageService.Mock())
			.AddSingleton<INotificationService>(INotificationService.Mock())
			.BuildServiceProvider();
	}
}
