using System.Diagnostics.CodeAnalysis;

namespace NatTypeTester.Infrastructure.Configuration;

// Dispose 可能在界面线程停止调度之后同步等锁，持锁期间的续体不能排回界面线程，所以都不回原上下文
internal sealed class AppConfigManager(IOptions<AppConfigStorageOptions> storageOptions, TimeProvider timeProvider) : IAppConfigWriter, IDisposable
{
	private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(300);

	private static readonly JsonElement DefaultConfig = JsonSerializer.SerializeToElement(new AppConfig().Normalize(), AppConfigJsonContext.Default.AppConfig);

	private static readonly JsonWriterOptions WriterOptions = new() { Indented = true, IndentCharacter = '\t', IndentSize = 1 };

	private readonly string _configPath = storageOptions.Value.FilePath;
	[SuppressMessage("Usage", "CA2213", Justification = "没有需要释放的等待句柄，释放后再次 Dispose 时 Wait 会抛异常")]
	private readonly SemaphoreSlim _lock = new(1, 1);
	[SuppressMessage("Usage", "CA2213", Justification = "没有定时器和链接，不需要释放，释放后再次 Dispose 时 Cancel 会抛异常")]
	private readonly CancellationTokenSource _disposal = new();
	private AppConfig? _config;
	private bool _isDirty;
	private bool _isSaveScheduled;
	private bool _isReadOnly;
	private bool _disposed;

	public async ValueTask<AppConfig> GetAsync(CancellationToken cancellationToken = default)
	{
		await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			return await GetOrLoadCoreAsync(cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_lock.Release();
		}
	}

	public async ValueTask UpdateAsync(Func<AppConfig, AppConfig> update, CancellationToken cancellationToken = default)
	{
		await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			AppConfig current = await GetOrLoadCoreAsync(cancellationToken).ConfigureAwait(false);
			_config = update(current).Normalize();
			_isDirty = true;
			ScheduleSave();
		}
		finally
		{
			_lock.Release();
		}
	}

	// 退出时同步写盘：调用线程的同步上下文可能已经不再调度；容器会对同一个实例调用多次
	public void Dispose()
	{
		_disposal.Cancel();
		_lock.Wait();

		try
		{
			if (!_disposed)
			{
				Save();
				_disposed = true;
			}
		}
		finally
		{
			_lock.Release();
		}
	}

	private async ValueTask<AppConfig> GetOrLoadCoreAsync(CancellationToken cancellationToken)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		return _config ??= await LoadAsync(cancellationToken).ConfigureAwait(false);
	}

	private async ValueTask<AppConfig> LoadAsync(CancellationToken cancellationToken)
	{
		AppConfig? config = null;

		try
		{
			await using FileStream stream = File.OpenRead(_configPath);
			config = await JsonSerializer.DeserializeAsync(stream, AppConfigJsonContext.Default.AppConfig, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException or JsonException)
		{
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// 文件暂时被占用时也读不到，不能用默认值覆盖用户的配置
			_isReadOnly = true;
		}

		return (config ?? new AppConfig()).Normalize();
	}

	private void ScheduleSave()
	{
		if (_isReadOnly || _isSaveScheduled)
		{
			return;
		}

		_isSaveScheduled = true;
		_ = SaveAfterDelayAsync(_disposal.Token);
	}

	private async Task SaveAfterDelayAsync(CancellationToken cancellationToken)
	{
		try
		{
			await Task.Delay(SaveDelay, timeProvider, cancellationToken).ConfigureAwait(false);
			await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// Dispose 自己写盘
			return;
		}

		try
		{
			_isSaveScheduled = false;
			Save();
		}
		finally
		{
			_lock.Release();
		}
	}

	private void Save()
	{
		if (_isReadOnly || !_isDirty || _config is not { } config)
		{
			return;
		}

		try
		{
			Write(config);
			_isDirty = false;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// 修改还在内存里，下次更新或退出时再写
		}
	}

	// 先写完临时文件再替换，写到一半中断时原文件不受影响
	private void Write(AppConfig config)
	{
		if (Path.GetDirectoryName(_configPath) is { Length: > 0 } directory)
		{
			Directory.CreateDirectory(directory);
		}

		JsonElement current = JsonSerializer.SerializeToElement(config, AppConfigJsonContext.Default.AppConfig);
		string tempPath = _configPath + ".tmp";

		using (FileStream stream = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.Read))
		using (Utf8JsonWriter writer = new(stream, WriterOptions))
		{
			writer.WriteStartObject();

			foreach (JsonProperty property in current.EnumerateObject())
			{
				if (!IsDefault(property))
				{
					property.WriteTo(writer);
				}
			}

			writer.WriteEndObject();
		}

		if (File.Exists(_configPath))
		{
			File.Replace(tempPath, _configPath, _configPath + ".bak");
		}
		else
		{
			File.Move(tempPath, _configPath);
		}
	}

	// 只写与默认值不同的键，以后改了默认值，没改过的设置也跟着变
	private static bool IsDefault(JsonProperty property)
	{
		return DefaultConfig.TryGetProperty(property.Name, out JsonElement defaultValue)
				&& (IsUnset(property.Value) && IsUnset(defaultValue) || JsonElement.DeepEquals(property.Value, defaultValue));

		// 空串和 null 都表示没有设置
		static bool IsUnset(JsonElement value)
		{
			return value.ValueKind is JsonValueKind.Null || value.ValueKind is JsonValueKind.String && value.ValueEquals(string.Empty);
		}
	}
}
