namespace NatTypeTester.Infrastructure.Http;

// 代理按请求从设置取得，调用又不频繁，所以每次新建 handler 并随客户端释放，不进 IHttpClientFactory 的池
internal sealed class ProxiedHttpClientFactory(IHttpClientFactory httpClientFactory)
{
	public HttpClient Create(ProxySettings? proxy)
	{
		if (proxy is null)
		{
			return httpClientFactory.CreateClient();
		}

		WebProxy webProxy = new($"socks5://{proxy.Server}");

		if (!string.IsNullOrWhiteSpace(proxy.UserName))
		{
			webProxy.Credentials = new NetworkCredential(proxy.UserName, proxy.Password);
		}

		return new HttpClient(new SocketsHttpHandler { Proxy = webProxy, AutomaticDecompression = DecompressionMethods.All });
	}
}
