namespace NatTypeTester.Infrastructure.Stun;

internal static class StunEndpointResolver
{
	public readonly record struct Socks5Proxy(IPEndPoint Server, Socks5Credential? Credential);

	public readonly record struct ResolvedEndpoints(IPEndPoint Server, IPEndPoint Local, Socks5Proxy? Proxy)
	{
		public IUdpProxy CreateUdpProxy(StunTestRequest request, bool dtls)
		{
			IUdpProxy proxy = Proxy is { } socks5 ? new Socks5UdpProxy(Local, socks5.Server, socks5.Credential) : new NoneUdpProxy(Local);

			if (!dtls)
			{
				return proxy;
			}

			try
			{
				return new DtlsProxy(proxy, GetTargetHost(request.Server), request.SkipCertificateValidation);
			}
			catch
			{
				// NoneUdpProxy 构造时就绑定了本地端口，DtlsProxy 拒绝 targetHost 时没有别人能释放它；两种内层代理的释放都同步完成
				proxy.DisposeAsync().AsTask().GetAwaiter().GetResult();
				throw;
			}
		}

		public ITcpProxy CreateTcpProxy(StunTestRequest request, bool tls)
		{
			ITcpProxy proxy = Proxy is { } socks5 ? new Socks5TcpProxy(socks5.Server, socks5.Credential) : new DirectTcpProxy();
			return tls ? new TlsTcpProxy(proxy, GetTargetHost(request.Server), request.SkipCertificateValidation) : proxy;
		}

		// 规范化 IP 字面量：HostEndpoint 接受 127.1 这类简写，TLS 库只接受标准写法；IPv6 也要去掉方括号
		private static string GetTargetHost(HostEndpoint server)
		{
			return IPAddress.TryParse(server.Host, out IPAddress? ip) ? ip.ToString() : server.Host;
		}
	}

	public static async Task<ResolvedEndpoints> ResolveAsync(StunTestRequest request, CancellationToken cancellationToken)
	{
		// 代理与 STUN 服务器的 DNS 解析互不依赖，并行执行
		Task<Socks5Proxy?> proxyTask = ResolveProxyAsync(request.Proxy, cancellationToken);
		Task<IPAddress> serverIpTask = ResolveAddressAsync(request.Server.Host, request.LocalEndPoint?.AddressFamily ?? AddressFamily.Unspecified, cancellationToken);
		await Task.WhenAll(proxyTask, serverIpTask);

		IPAddress serverIp = await serverIpTask;
		IPEndPoint local = request.LocalEndPoint ?? new IPEndPoint(serverIp.AddressFamily is AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, IPEndPoint.MinPort);

		return new ResolvedEndpoints(new IPEndPoint(serverIp, request.Server.Port), local, await proxyTask);
	}

	private static async Task<Socks5Proxy?> ResolveProxyAsync(ProxySettings? proxy, CancellationToken cancellationToken)
	{
		if (proxy is null)
		{
			return null;
		}

		// 与 HTTP 代理相同，填了用户名才认证
		Socks5Credential? credential = string.IsNullOrWhiteSpace(proxy.UserName) ? null : new Socks5Credential(proxy.UserName, proxy.Password ?? string.Empty);
		IPAddress address = await ResolveAddressAsync(proxy.Server.Host, AddressFamily.Unspecified, cancellationToken);

		return new Socks5Proxy(new IPEndPoint(address, proxy.Server.Port), credential);
	}

	private static async Task<IPAddress> ResolveAddressAsync(string hostname, AddressFamily family, CancellationToken cancellationToken)
	{
		IPAddress[] addresses = await Dns.GetHostAddressesAsync(hostname, family, cancellationToken);

		return addresses.Length > 0 ? addresses[0] : throw new SocketException((int)SocketError.NoData);
	}
}
