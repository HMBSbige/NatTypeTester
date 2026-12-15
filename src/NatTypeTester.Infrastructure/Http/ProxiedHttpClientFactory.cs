namespace NatTypeTester.Infrastructure.Http;

internal sealed class ProxiedHttpClientFactory(IHttpClientFactory httpClientFactory)
{
	public HttpClient Create(ProxySettings? proxy)
	{
		HttpClient client = proxy is null ? httpClientFactory.CreateClient() : new HttpClient(CreateProxyHandler(proxy));
		client.Timeout = TimeSpan.FromSeconds(15);
		return client;
	}

	// 代理随设置变化，不能用 IHttpClientFactory 池化的 handler
	private static SocketsHttpHandler CreateProxyHandler(ProxySettings proxy)
	{
		WebProxy webProxy = new($"socks5://{proxy.Server}");

		if (!string.IsNullOrWhiteSpace(proxy.UserName))
		{
			webProxy.Credentials = new NetworkCredential(proxy.UserName, proxy.Password);
		}

		return new SocketsHttpHandler { Proxy = webProxy, AutomaticDecompression = DecompressionMethods.All };
	}
}
