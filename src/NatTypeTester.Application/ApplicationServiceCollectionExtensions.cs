namespace NatTypeTester.Application;

public static class ApplicationServiceCollectionExtensions
{
	public static IServiceCollection AddApplication(this IServiceCollection services)
	{
		services.TryAddSingleton(TimeProvider.System);
		services.TryAddSingleton<ILocalEndPointService, LocalEndPointAppService>();
		services.TryAddSingleton<IRfc3489AppService, Rfc3489AppService>();
		services.TryAddSingleton<IRfc5780AppService, Rfc5780AppService>();
		services.TryAddSingleton<IStunServerListAppService, StunServerListAppService>();
		services.TryAddSingleton<IUpdateAppService, UpdateAppService>();
		services.TryAddSingleton<ISettingsAppService, SettingsAppService>();

		return services;
	}
}
