namespace STUN.Enums;

/// <summary>The classic NAT and firewall classification inferred from RFC 3489 UDP tests.</summary>
public enum NatType
{
	/// <summary>Discovery is incomplete or the tests were inconclusive.</summary>
	Unknown,

	/// <summary>A server response did not meet the requirements of the classic discovery tests.</summary>
	UnsupportedServer,

	/// <summary>The initial Binding request timed out, suggesting that UDP traffic is blocked.</summary>
	UdpBlocked,

	/// <summary>No translation was observed, and a reply arrived from an uncontacted IP address and port.</summary>
	OpenInternet,

	/// <summary>No translation was observed, but the request for a reply from an alternate endpoint timed out.</summary>
	SymmetricUdpFirewall,

	/// <summary>The NAT reuses one mapping across destinations and accepts packets from any source.</summary>
	FullCone,

	/// <summary>The NAT reuses one mapping but accepts packets only from previously contacted IP addresses, on any port.</summary>
	RestrictedCone,

	/// <summary>The NAT reuses one mapping but accepts packets only from the exact endpoints previously contacted.</summary>
	PortRestrictedCone,

	/// <summary>The NAT creates a distinct mapping for each destination and accepts replies only from that destination.</summary>
	Symmetric
}
