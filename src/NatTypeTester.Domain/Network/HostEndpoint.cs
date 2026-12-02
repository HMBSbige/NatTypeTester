using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net.Sockets;

namespace NatTypeTester.Domain.Network;

// IPv6 地址带方括号时，Host 保留方括号
public sealed record HostEndpoint(string Host, ushort Port)
{
	public static bool TryParse(string? s, ushort defaultPort, [NotNullWhen(true)] out HostEndpoint? result)
	{
		result = null;

		if (string.IsNullOrEmpty(s))
		{
			return false;
		}

		ReadOnlySpan<char> span = s;
		int hostLength = span.Length;
		int pos = span.LastIndexOf(':');

		// 不带方括号的 IPv6 地址含多个冒号，整串都是主机
		if (pos > 0 && (span[pos - 1] is ']' || span.Slice(0, pos).LastIndexOf(':') is -1))
		{
			hostLength = pos;
		}

		ReadOnlySpan<char> host = span.Slice(0, hostLength);
		ushort port = defaultPort;

		if (hostLength != span.Length && !ushort.TryParse(span.Slice(hostLength + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out port))
		{
			return false;
		}

		string hostString = hostLength == s.Length ? s : host.ToString();

		if (Uri.CheckHostName(hostString) is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6))
		{
			return false;
		}

		result = new HostEndpoint(hostString, port);
		return true;
	}

	public override string ToString()
	{
		return IPAddress.TryParse(Host, out IPAddress? ip) && ip.AddressFamily is AddressFamily.InterNetworkV6 ? $"[{ip}]:{Port}" : $"{Host}:{Port}";
	}

	// 端口等于 omittedPort 时只输出主机，保持用户写下的形式
	public string ToString(ushort omittedPort)
	{
		return Port == omittedPort ? Host : ToString();
	}
}
