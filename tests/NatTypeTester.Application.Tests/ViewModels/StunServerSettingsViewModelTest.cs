using NatTypeTester.ViewModels.Settings;
using ReactiveUI.Primitives;
using System.Collections.ObjectModel;

namespace NatTypeTester.Application.Tests.ViewModels;

public sealed class StunServerSettingsViewModelTest
{
	[Test]
	public async Task ReplacingTheListPersistsOnlyChangesToTheNewServersAsync(CancellationToken cancellationToken)
	{
		SettingsAppService settings = new(new FakeConfigManager(new AppConfig { StunServers = ["old.example"], StunServerListUri = "servers.txt" }));
		IStunServerListAppServiceMock servers = IStunServerListAppService.Mock();
		servers.LoadAsync(AnyArgs()).Returns(["new.example", "other.example"]);
		using ConnectionSettingsViewModel connection = new(settings);
		using StunServerSettingsViewModel model = new(settings, connection, servers, INotificationService.Mock());
		model.ApplySettings(await settings.GetAsync(cancellationToken));
		ObservableCollection<string> previous = model.StunServers;

		await model.LoadStunServerListCommand.Execute().ToTask(cancellationToken);
		IReadOnlyList<string> loaded = (await settings.GetAsync(cancellationToken)).StunServers;
		model.StunServers.RemoveAt(0);
		previous.Add("stale.example");

		await Assert.That(loaded).IsEquivalentTo(["new.example", "other.example"], CollectionOrdering.Matching);
		await Assert.That((await settings.GetAsync(cancellationToken)).StunServers).HasSingleItem().Item.IsEqualTo("other.example");
	}
}
