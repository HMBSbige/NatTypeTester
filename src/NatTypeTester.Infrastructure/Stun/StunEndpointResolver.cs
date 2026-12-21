namespace NatTypeTester.Infrastructure.Stun;

internal static class StunEndpointResolver
{
	public readonly record struct Socks5Proxy(IPEndPoint Server, Socks5Credential? Credential);

	public readonly record struct ResolvedEndpoints(IPEndPoint Server, IPEndPoint Local, Socks5Proxy? Proxy)
	{
		public StunClient CreateClient(StunTestRequest request, TransportType transport)
		{
			return transport switch
			{
				TransportType.Udp or TransportType.Dtls => new StunUdpClient(CreateUdpProxy(request, transport is TransportType.Dtls)),
				TransportType.Tcp or TransportType.Tls => new StunTcpClient(Local, CreateTcpProxy(request, transport is TransportType.Tls))
			};
		}

		private IUdpProxy CreateUdpProxy(StunTestRequest request, bool dtls)
		{
			IUdpProxy proxy = Proxy is { } socks5 ? new Socks5UdpProxy(Local, socks5.Server, socks5.Credential) : new NoneUdpProxy(Local);
			return dtls ? new DtlsProxy(proxy, GetTargetHost(request.Server), request.SkipCertificateValidation) : proxy;
		}

		private ITcpProxy CreateTcpProxy(StunTestRequest request, bool tls)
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
		AddressFamily localFamily = request.LocalEndPoint?.AddressFamily ?? AddressFamily.Unspecified;
		// 使用 SOCKS5 时，本机连接的是代理，代理和 STUN 服务器可以使用不同的 IP 版本
		Task<Socks5Proxy?> proxyTask = ResolveProxyAsync(request.Proxy, localFamily, cancellationToken);
		Task<IPAddress> serverIpTask = ResolveAddressAsync(request.Server.Host, request.Proxy is null ? localFamily : AddressFamily.Unspecified, cancellationToken);
		await Task.WhenAll(proxyTask, serverIpTask);

		IPAddress serverIp = await serverIpTask;
		Socks5Proxy? proxy = await proxyTask;
		AddressFamily connectionFamily = proxy?.Server.AddressFamily ?? serverIp.AddressFamily;
		IPEndPoint local = request.LocalEndPoint ?? new IPEndPoint(connectionFamily is AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, IPEndPoint.MinPort);

		return new ResolvedEndpoints(new IPEndPoint(serverIp, request.Server.Port), local, proxy);
	}

	private static async Task<Socks5Proxy?> ResolveProxyAsync(ProxySettings? proxy, AddressFamily family, CancellationToken cancellationToken)
	{
		if (proxy is null)
		{
			return null;
		}

		Socks5Credential? credential = proxy.Credential is { } auth ? new Socks5Credential(auth.UserName, auth.Password) : null;
		IPAddress address = await ResolveAddressAsync(proxy.Server.Host, family, cancellationToken);

		return new Socks5Proxy(new IPEndPoint(address, proxy.Server.Port), credential);
	}

	private static async Task<IPAddress> ResolveAddressAsync(string hostname, AddressFamily family, CancellationToken cancellationToken)
	{
		IPAddress[] addresses = await Dns.GetHostAddressesAsync(hostname, family, cancellationToken);

		return addresses.Length > 0 ? addresses[0] : throw new SocketException((int)SocketError.NoData);
	}
}
