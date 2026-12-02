namespace NatTypeTester.Infrastructure.Http;

internal static class HttpServiceCollectionExtensions
{
	public static IServiceCollection AddHttpClients(this IServiceCollection services)
	{
		services.AddHttpClient();
		services.TryAddSingleton<ProxiedHttpClientFactory>();

		return services;
	}
}
