namespace STUN.Enums;

/// <summary>How the destination affects the mapping of a fixed local endpoint in RFC 5780 discovery.</summary>
public enum MappingBehavior
{
	/// <summary>The mapping test has not run or is still in progress.</summary>
	Unknown,

	/// <summary>The server advertised no usable alternate endpoint with a different IP address and port.</summary>
	UnsupportedServer,

	/// <summary>The mapped endpoint matches the local endpoint, so no translation was observed.</summary>
	Direct,

	/// <summary>The NAT reuses the same mapping across destinations.</summary>
	EndpointIndependent,

	/// <summary>The mapping changes with the destination IP address but not the destination port.</summary>
	AddressDependent,

	/// <summary>The mapping changes even when only the destination port changes.</summary>
	AddressAndPortDependent,

	/// <summary>A follow-up request yielded no usable mapping for the original local endpoint.</summary>
	Fail
}
