namespace NatTypeTester.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
	public static IServiceCollection AddInfrastructure(this IServiceCollection services)
	{
		services.AddAppConfiguration();
		services.ConfigureHttpClientDefaults(static builder => builder.UseSocketsHttpHandler(static (handler, _) => handler.AutomaticDecompression = DecompressionMethods.All));
		services.TryAddSingleton<ProxiedHttpClientFactory>();

		services.TryAddSingleton<IUpdateChecker, GitHubUpdateChecker>();
		services.TryAddSingleton<IStunServerListSource, StunServerListSource>();
		services.TryAddSingleton<IClassicNatTester, StunClassicNatTester>();
		services.TryAddSingleton<INatBehaviorTester, StunNatBehaviorTester>();
		services.TryAddSingleton<ILocalAddressProbe, NetworkInterfaceAddressProbe>();

		return services;
	}
}
