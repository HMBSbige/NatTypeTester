namespace NatTypeTester.Domain.Shared.Network;

public sealed record ProxyCredential
{
	private ProxyCredential(string userName, string password)
	{
		UserName = userName;
		Password = password;
	}

	public string UserName { get; }

	public string Password { get; }

	public static ProxyCredential? Create(string? userName, string? password)
	{
		return string.IsNullOrWhiteSpace(userName) ? null : new ProxyCredential(userName, password ?? string.Empty);
	}
}
