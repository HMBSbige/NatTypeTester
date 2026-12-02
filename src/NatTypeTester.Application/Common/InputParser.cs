namespace NatTypeTester.Application.Common;

internal static class InputParser
{
	// 全部输入在访问网络之前解析，有误时不必等 DNS
	public static StunTestRequest ParseStunTest(StunTestInput input, ushort defaultPort)
	{
		return new StunTestRequest(ParseStunServer(input.StunServer, defaultPort), ToProxySettings(input.Proxy), ParseLocalEndPoint(input.LocalEndPoint), input.SkipCertificateValidation);
	}

	public static HostEndpoint ParseStunServer(string stunServer, ushort defaultPort)
	{
		return HostEndpoint.TryParse(stunServer, defaultPort, out HostEndpoint? server) ? server : throw new UserFriendlyException(new InputFailure.InvalidStunServer());
	}

	public static IPEndPoint? ParseLocalEndPoint(string? localEndPoint)
	{
		if (string.IsNullOrWhiteSpace(localEndPoint))
		{
			return null;
		}

		return IPEndPoint.TryParse(localEndPoint, out IPEndPoint? result) ? result : throw new UserFriendlyException(new InputFailure.InvalidLocalEndPoint());
	}

	// STUN 测试和 HTTP 请求共用这套规则：用户选了代理就必须走代理，配置无效时报错，不回退直连
	public static ProxySettings? ToProxySettings(ProxyOptions proxyOptions)
	{
		return proxyOptions.Type switch
		{
			ProxyType.Plain => null,
			ProxyType.Socks5 when HostEndpoint.TryParse(proxyOptions.Server, NetworkConsts.DefaultSocks5Port, out HostEndpoint? server) => new ProxySettings(server, proxyOptions.UserName, proxyOptions.Password),
			ProxyType.Socks5 => throw new UserFriendlyException(new InputFailure.InvalidProxyAddress())
		};
	}
}
