namespace NatTypeTester.Infrastructure.Configuration;

internal static class AppConfigurationServiceCollectionExtensions
{
	public static IServiceCollection AddAppConfiguration(this IServiceCollection services)
	{
		services.AddOptions<AppConfigStorageOptions>();
		services.TryAddSingleton(TimeProvider.System);
		// 读写的是同一份配置，必须是同一个实例
		services.TryAddSingleton<AppConfigManager>();
		services.TryAddSingleton<IAppConfigReader>(static provider => provider.GetRequiredService<AppConfigManager>());
		services.TryAddSingleton<IAppConfigWriter>(static provider => provider.GetRequiredService<AppConfigManager>());

		return services;
	}
}
