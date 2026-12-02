namespace NatTypeTester.Application.Contracts.Settings;

public interface ISettingsAppService
{
	Task<AppSettingsDto> GetAsync(CancellationToken cancellationToken = default);

	Task UpdateAsync(Func<AppSettingsDto, AppSettingsDto> update, CancellationToken cancellationToken = default);
}
