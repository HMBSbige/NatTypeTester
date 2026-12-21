namespace STUN.Enums;

/// <summary>How the NAT filters incoming UDP packets, as inferred by RFC 5780 discovery.</summary>
public enum FilteringBehavior
{
	/// <summary>The filtering test has not run or is still in progress.</summary>
	Unknown,

	/// <summary>The server advertised no usable alternate endpoint, sent an invalid reply, or replied from the wrong source.</summary>
	UnsupportedServer,

	/// <summary>Packets can arrive from any source IP address and port.</summary>
	EndpointIndependent,

	/// <summary>Packets can arrive only from previously contacted IP addresses, regardless of source port.</summary>
	AddressDependent,

	/// <summary>Packets can arrive only from an IP address and port the client has contacted.</summary>
	AddressAndPortDependent,

	/// <summary>Filtering discovery does not apply to the transport used for the query.</summary>
	None
}
