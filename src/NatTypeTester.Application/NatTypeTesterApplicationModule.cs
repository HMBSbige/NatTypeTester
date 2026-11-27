namespace NatTypeTester.Application;

public static class NatTypeTesterApplicationServiceCollectionExtensions
{
	public static IServiceCollection AddNatTypeTesterApplication(this IServiceCollection services)
	{
		services.AddNatTypeTesterApplicationContracts();
		services.AddNatTypeTesterDomain();

		services.AddHttpClient();
		services.TryAddSingleton<IDnsClient, SystemDnsClient>();
		services.TryAddTransient<StunTestInputResolver>();
		services.TryAddSingleton<ILocalEndPointProvider, LocalEndPointProvider>();
		services.TryAddTransient<IRfc3489AppService, Rfc3489AppService>();
		services.TryAddTransient<IRfc5780AppService, Rfc5780AppService>();
		services.TryAddTransient<IStunServerListAppService, StunServerListAppService>();
		services.TryAddTransient<IUpdateAppService, UpdateAppService>();

		return services;
	}
}
