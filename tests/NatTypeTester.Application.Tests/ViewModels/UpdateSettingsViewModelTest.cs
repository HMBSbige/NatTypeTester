using NatTypeTester.Domain.Shared.Localization;
using NatTypeTester.ViewModels.Settings;

namespace NatTypeTester.Application.Tests.ViewModels;

public sealed class UpdateSettingsViewModelTest
{
	[Test]
	public async Task AutomaticChecksRemindOnceForEachNewVersionAsync(CancellationToken cancellationToken)
	{
		FakeUpdateAppService updates = new();
		RecordingNotifications notifications = new();
		FakeTimeProvider time = new();
		using UpdateSettingsViewModel viewModel = Create(updates, notifications, time);

		viewModel.StartAutoCheck();
		await TestWait.UntilAsync(() => updates.Checks == 1, "the first check runs", cancellationToken);
		updates.Latest = "4.1.0";
		time.Advance(UpdateSettingsViewModel.AutoCheckPollInterval);
		await TestWait.UntilAsync(() => !notifications.Shown.IsEmpty, "the new version is announced", cancellationToken);
		time.Advance(UpdateSettingsViewModel.AutoCheckPollInterval);
		await TestWait.UntilAsync(() => updates.Checks == 3, "the same version is checked again", cancellationToken);
		updates.Latest = "4.2.0";
		time.Advance(UpdateSettingsViewModel.AutoCheckPollInterval);
		await TestWait.UntilAsync(() => notifications.Shown.Count == 2, "the newer version is announced", cancellationToken);

		await Assert.That(notifications.Shown.Select(static shown => shown.Message)).IsEquivalentTo([NewVersionMessage("4.1.0"), NewVersionMessage("4.2.0")], CollectionOrdering.Matching);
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

	// 应用层判断是否到期，这里每次都当作到期
	private sealed class FakeUpdateAppService : IUpdateAppService
	{
		private int _checks;

		public string CurrentVersion => "4.0.0";

		public string Latest { get; set; } = "4.0.0";

		public int Checks => Volatile.Read(ref _checks);

		public Task<UpdateCheckResult> CheckForUpdateAsync(UpdateCheckInput input, CancellationToken cancellationToken = default)
		{
			UpdateCheckResult result = new(Latest != CurrentVersion, Latest);
			Interlocked.Increment(ref _checks);
			return Task.FromResult(result);
		}

		public async Task<UpdateCheckResult?> CheckIfDueAsync(UpdateCheckInput input, CancellationToken cancellationToken = default)
		{
			return await CheckForUpdateAsync(input, cancellationToken);
		}
	}
}
