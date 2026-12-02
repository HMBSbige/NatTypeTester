namespace NatTypeTester.Domain.Network;

// 有值时必须经 SOCKS5 代理连接，null 表示直连
public sealed record ProxySettings(HostEndpoint Server, string? UserName, string? Password);
