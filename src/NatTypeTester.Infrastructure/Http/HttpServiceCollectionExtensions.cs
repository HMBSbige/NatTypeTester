namespace NatTypeTester.Infrastructure.Http;

internal static class HttpServiceCollectionExtensions
{
	public static IServiceCollection AddHttpClients(this IServiceCollection services)
	{
		services.AddHttpClient();
		services.ConfigureHttpClientDefaults(static builder => builder.UseSocketsHttpHandler(static (handler, _) => handler.AutomaticDecompression = DecompressionMethods.All));
		services.TryAddSingleton<ProxiedHttpClientFactory>();

		return services;
	}
}
