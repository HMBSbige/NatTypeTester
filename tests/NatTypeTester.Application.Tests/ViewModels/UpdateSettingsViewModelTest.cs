using NatTypeTester.Domain.Shared.Localization;
using NatTypeTester.ViewModels.Settings;

namespace NatTypeTester.Application.Tests.ViewModels;

public sealed class UpdateSettingsViewModelTest
{
	[Test]
	public async Task AutomaticChecksRemindOnceForEachNewVersionAsync(CancellationToken cancellationToken)
	{
		using SemaphoreSlim checks = new(0);
		FakeUpdateAppService updates = new(checks);
		RecordingNotifications notifications = new();
		FakeTimeProvider time = new();
		using UpdateSettingsViewModel viewModel = Create(updates, notifications, time);

		viewModel.StartAutoCheck();
		await checks.WaitAsync(cancellationToken);

		await PollAsync("4.1.0");
		await PollAsync("4.1.0");
		await PollAsync("4.2.0");
		// 检查按顺序执行，等到下一次检查才能确定 4.2.0 的结果已经处理完
		await PollAsync(null);

		await Assert.That(notifications.Shown.Select(static shown => shown.Message)).IsEquivalentTo([NewVersionMessage("4.1.0"), NewVersionMessage("4.2.0")], CollectionOrdering.Matching);

		async Task PollAsync(string? latest)
		{
			updates.Latest = latest;
			time.Advance(UpdateSettingsViewModel.AutoCheckPollInterval);
			await checks.WaitAsync(cancellationToken);
		}
	}

	private static UpdateSettingsViewModel Create(FakeUpdateAppService updates, RecordingNotifications notifications, FakeTimeProvider time)
	{
		SettingsAppService settings = new(new FakeConfigManager());
		return new UpdateSettingsViewModel(settings, new ConnectionSettingsViewModel(settings), updates, notifications, new PlatformStub(), time);
	}

	private static string NewVersionMessage(string version)
	{
		return NatTypeTesterLanguage.Current.NewVersionAvailable.ToString(version);
	}

	private sealed class FakeUpdateAppService(SemaphoreSlim checks) : IUpdateAppService
	{
		public string CurrentVersion => "4.0.0";

		public string? Latest { get; set; } = "4.0.0";

		public Task<UpdateCheckResult> CheckForUpdateAsync(UpdateCheckInput input, CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}

		public Task<UpdateCheckResult?> CheckIfDueAsync(UpdateCheckInput input, CancellationToken cancellationToken = default)
		{
			UpdateCheckResult? result = Latest is { } latest ? new(latest != CurrentVersion, latest) : null;
			checks.Release();
			return Task.FromResult(result);
		}
	}
}
