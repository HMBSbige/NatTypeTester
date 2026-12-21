namespace STUN.Client;

/// <summary>Selects which tests to run after the initial Binding request.</summary>
public enum StunTest
{
	/// <summary>Test filtering on plain UDP, then mapping. Other transports skip filtering.</summary>
	Query,

	/// <summary>Stop after obtaining the endpoint observed by the server.</summary>
	Binding,

	/// <summary>Compare mappings across server addresses and ports without testing filtering.</summary>
	Mapping,

	/// <summary>Test which alternate sources can send replies. Requires plain UDP.</summary>
	Filtering
}
