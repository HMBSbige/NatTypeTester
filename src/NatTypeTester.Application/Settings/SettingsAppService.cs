namespace NatTypeTester.Application.Settings;

internal sealed class SettingsAppService(IAppConfigWriter configWriter) : ISettingsAppService
{
	public async Task<AppSettingsDto> GetAsync(CancellationToken cancellationToken = default)
	{
		return (await configWriter.GetAsync(cancellationToken)).ToSettingsDto();
	}

	public Task UpdateAsync(Func<AppSettingsDto, AppSettingsDto> update, CancellationToken cancellationToken = default)
	{
		return configWriter.UpdateAsync(config => config.With(update(config.ToSettingsDto())), cancellationToken).AsTask();
	}
}
