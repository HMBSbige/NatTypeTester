namespace NatTypeTester.Domain.Shared.Stun;

public static class TransportTypeExtensions
{
	extension(TransportType transport)
	{
		// 过滤测试要收到来自备用地址的响应，而 TCP、TLS 连接和 DTLS 会话都只认建立时的对端
		public bool SupportsFilteringTest => transport is TransportType.Udp;

		public bool UsesTls => transport is TransportType.Tls or TransportType.Dtls;
	}
}
