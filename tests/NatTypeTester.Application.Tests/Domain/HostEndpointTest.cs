namespace NatTypeTester.Application.Tests.Domain;

public sealed class HostEndpointTest
{
	private const ushort OmittedPort = StunConsts.DefaultPort;

	[Test]
	[Arguments("www.google.com:0", StunConsts.DefaultPort, "www.google.com", (ushort)0, "www.google.com:0", "www.google.com:0")]
	[Arguments("www.google.com", StunConsts.DefaultPort, "www.google.com", StunConsts.DefaultPort, "www.google.com:3478", "www.google.com")]
	[Arguments("stun.example.com", StunConsts.DefaultTlsPort, "stun.example.com", StunConsts.DefaultTlsPort, "stun.example.com:5349", "stun.example.com:5349")]
	[Arguments("stun.example.com:3478", StunConsts.DefaultTlsPort, "stun.example.com", StunConsts.DefaultPort, "stun.example.com:3478", "stun.example.com")]
	[Arguments("1.1.1.1:1919", StunConsts.DefaultPort, "1.1.1.1", (ushort)1919, "1.1.1.1:1919", "1.1.1.1:1919")]
	[Arguments("1.1.1.1", StunConsts.DefaultPort, "1.1.1.1", StunConsts.DefaultPort, "1.1.1.1:3478", "1.1.1.1")]
	[Arguments("2001:db8:1234:5678:11:2233:4455:6677", StunConsts.DefaultPort, "2001:db8:1234:5678:11:2233:4455:6677", StunConsts.DefaultPort, "[2001:db8:1234:5678:11:2233:4455:6677]:3478", "2001:db8:1234:5678:11:2233:4455:6677")]
	[Arguments("[2001:db8:1234:5678:11:2233:4455:6677]", StunConsts.DefaultPort, "[2001:db8:1234:5678:11:2233:4455:6677]", StunConsts.DefaultPort, "[2001:db8:1234:5678:11:2233:4455:6677]:3478", "[2001:db8:1234:5678:11:2233:4455:6677]")]
	[Arguments("[2001:db8:1234:5678:11:2233:4455:6677]:1919", StunConsts.DefaultPort, "[2001:db8:1234:5678:11:2233:4455:6677]", (ushort)1919, "[2001:db8:1234:5678:11:2233:4455:6677]:1919", "[2001:db8:1234:5678:11:2233:4455:6677]:1919")]
	[Arguments(null, StunConsts.DefaultPort, null, (ushort)0, null, null)]
	[Arguments("", StunConsts.DefaultPort, null, (ushort)0, null, null)]
	[Arguments("www.google.com:114514", StunConsts.DefaultPort, null, (ushort)0, null, null)]
	[Arguments("/dw.[/[:114", StunConsts.DefaultPort, null, (ushort)0, null, null)]
	[Arguments("2001:db8:1234:5678:11:2233:4455:6677:65535", StunConsts.DefaultPort, null, (ushort)0, null, null)]
	public async Task ParsesAndFormatsAsync(string? input, ushort defaultPort, string? host, ushort port, string? text, string? textWithPortOmitted)
	{
		bool isParsed = HostEndpoint.TryParse(input, defaultPort, out HostEndpoint? endpoint);

		using (Assert.Multiple())
		{
			await Assert.That(isParsed).IsEqualTo(host is not null);
			await Assert.That(endpoint?.Host).IsEqualTo(host);
			await Assert.That(endpoint?.Port ?? 0).IsEqualTo(port);
			await Assert.That(endpoint?.ToString()).IsEqualTo(text);
			await Assert.That(endpoint?.ToString(OmittedPort)).IsEqualTo(textWithPortOmitted);
		}
	}
}
