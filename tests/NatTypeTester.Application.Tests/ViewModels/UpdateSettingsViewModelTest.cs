using NatTypeTester.Domain.Shared.Localization;
using NatTypeTester.ViewModels.Settings;

namespace NatTypeTester.Application.Tests.ViewModels;

public sealed class UpdateSettingsViewModelTest
{
	[Test]
	public async Task AutomaticChecksRemindOnceForEachNewVersionAsync(CancellationToken cancellationToken)
	{
		using SemaphoreSlim checks = new(0);
		Queue<UpdateCheckResult?> results = new([new(false, "4.0.0"), new(true, "4.1.0"), new(true, "4.1.0"), new(true, "4.2.0"), null]);
		IUpdateAppServiceMock updates = IUpdateAppService.Mock();
		updates.CheckIfDueAsync(AnyArgs()).Returns(() =>
		{
			UpdateCheckResult? result = results.Dequeue();
			checks.Release();
			return result;
		});
		INotificationServiceMock notifications = INotificationService.Mock();
		Arg<string> messages = Any();
		notifications.Show(Any(), messages, Any());
		FakeTimeProvider time = new();
		SettingsAppService settings = new(new FakeConfigManager());
		using UpdateSettingsViewModel viewModel = new(settings, new ConnectionSettingsViewModel(settings), updates, notifications, ILauncherService.Mock(), time);

		viewModel.StartAutoCheck();
		await checks.WaitAsync(cancellationToken);

		// 检查按顺序执行，等到下一次检查才能确定上一次的结果已经处理完
		while (results.Count > 0)
		{
			time.Advance(UpdateSettingsViewModel.AutoCheckPollInterval);
			await checks.WaitAsync(cancellationToken);
		}

		string?[] expected = [NewVersionMessage("4.1.0"), NewVersionMessage("4.2.0")];
		await Assert.That(messages.Values).IsEquivalentTo(expected, CollectionOrdering.Matching);
	}

	private static string NewVersionMessage(string version)
	{
		return NatTypeTesterLanguage.Current.NewVersionAvailable.ToString(version);
	}
}
