namespace NatTypeTester.Application.Tests.Infrastructure;

public sealed class AppConfigManagerTest : IDisposable
{
	private readonly TestDirectory _directory = new();

	private string ConfigPath => _directory.Combine("config.json");

	public void Dispose()
	{
		_directory.Dispose();
	}

	[Test]
	public async Task PublishedSnapshotIsNotChangedByLaterUpdatesAsync(CancellationToken cancellationToken)
	{
		using AppConfigManager manager = Create(new FakeTimeProvider());
		AppConfig before = await manager.GetAsync(cancellationToken);

		await manager.UpdateAsync(static config => config with { Language = "zh-Hans", StunServers = [.. config.StunServers, "stun.example.com"] }, cancellationToken);
		AppConfig after = await manager.GetAsync(cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(before.Language).IsNull();
			await Assert.That(before.StunServers).IsEquivalentTo(ConfigurationConsts.DefaultStunServers, CollectionOrdering.Matching);
			await Assert.That(after.Language).IsEqualTo("zh-Hans");
			await Assert.That(after.StunServers).Contains("stun.example.com");
		}
	}

	[Test]
	public async Task UpdatesAreSavedWithoutDefaultValuesOnlyAfterTheDelayAsync(CancellationToken cancellationToken)
	{
		FakeTimeProvider time = new();
		using AppConfigManager manager = Create(time);
		TaskCompletionSource fileSaved = new(TaskCreationOptions.RunContinuationsAsynchronously);
		using FileSystemWatcher watcher = new(_directory.Root, Path.GetFileName(ConfigPath));
		watcher.Created += (_, _) => fileSaved.TrySetResult();
		watcher.Renamed += (_, _) => fileSaved.TrySetResult();
		watcher.Error += (_, e) => fileSaved.TrySetException(e.GetException());
		watcher.EnableRaisingEvents = true;

		await manager.UpdateAsync(static config => config with { Language = "zh-Hans" }, cancellationToken);
		time.Advance(TimeSpan.FromMilliseconds(299));
		// 等到锁：已经在排队的保存会先写完
		await manager.GetAsync(cancellationToken);
		bool isSavedEarly = File.Exists(ConfigPath);
		time.Advance(TimeSpan.FromMilliseconds(1));
		await fileSaved.Task.WaitAsync(cancellationToken);

		JsonObject? saved = JsonNode.Parse(await File.ReadAllTextAsync(ConfigPath, cancellationToken)) as JsonObject;

		using (Assert.Multiple())
		{
			await Assert.That(isSavedEarly).IsFalse();
			await Assert.That(saved?.Select(static property => property.Key)).IsEquivalentTo([nameof(AppConfig.Language)]);
			await Assert.That((await ReloadAsync(cancellationToken)).Language).IsEqualTo("zh-Hans");
		}
	}

	[Test]
	public async Task PendingChangesAreFlushedOnDisposeAsync(CancellationToken cancellationToken)
	{
		AppConfigManager manager = Create(new FakeTimeProvider());
		await manager.UpdateAsync(static config => config with { Language = "zh-Hans" }, cancellationToken);
		bool isSavedBeforeDispose = File.Exists(ConfigPath);

		manager.Dispose();

		using (Assert.Multiple())
		{
			await Assert.That(isSavedBeforeDispose).IsFalse();
			await Assert.That((await ReloadAsync(cancellationToken)).Language).IsEqualTo("zh-Hans");
		}
	}

	[Test]
	public async Task ConfigThatCannotBeReadIsNeverOverwrittenAsync(CancellationToken cancellationToken)
	{
		const string content = """{ "Language": "en" }""";
		await File.WriteAllTextAsync(ConfigPath, content, cancellationToken);
		AppConfig loaded;

		using (AppConfigManager manager = Create(new FakeTimeProvider()))
		{
			await using (new FileStream(ConfigPath, FileMode.Open, FileAccess.Read, FileShare.None))
			{
				loaded = await manager.GetAsync(cancellationToken);
			}

			await manager.UpdateAsync(static config => config with { Language = "zh-Hans" }, cancellationToken);
		}

		using (Assert.Multiple())
		{
			await Assert.That(loaded.Language).IsNull();
			await Assert.That(await File.ReadAllTextAsync(ConfigPath, cancellationToken)).IsEqualTo(content);
		}
	}

	private AppConfigManager Create(TimeProvider time)
	{
		return new AppConfigManager(Options.Create(new AppConfigStorageOptions { FilePath = ConfigPath }), time);
	}

	private async Task<AppConfig> ReloadAsync(CancellationToken cancellationToken)
	{
		using AppConfigManager manager = Create(TimeProvider.System);
		return await manager.GetAsync(cancellationToken);
	}
}
