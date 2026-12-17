namespace NatTypeTester.Application.Contracts.Network;

public sealed record ProxyOptions
{
	public static ProxyOptions Direct { get; } = new(ProxyType.Plain, null, null);

	private ProxyOptions(ProxyType type, string? server, ProxyCredential? credential)
	{
		Type = type;
		Server = server;
		Credential = credential;
	}

	public ProxyType Type { get; }

	public string? Server { get; }

	public ProxyCredential? Credential { get; }

	// 只保留影响连接的参数，未启用的设置不参与结果缓存比较。
	public static ProxyOptions Create(ProxyType type, string? server, string? userName = null, string? password = null)
	{
		return type is ProxyType.Plain ? Direct : new ProxyOptions(type, server, ProxyCredential.Create(userName, password));
	}
}
