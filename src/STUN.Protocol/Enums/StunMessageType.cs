namespace STUN.Enums;

/// <summary>STUN message type codes for the Binding method.</summary>
public enum StunMessageType : ushort
{
	/// <summary>Asks the server to report the client's mapped endpoint.</summary>
	BindingRequest = 0x0001,

	/// <summary>A one-way message that can refresh a NAT binding without eliciting a response.</summary>
	BindingIndication = 0x0011,

	/// <summary>A successful response to a Binding request.</summary>
	BindingResponse = 0x0101,

	/// <summary>A response reporting why a Binding request failed.</summary>
	BindingErrorResponse = 0x0111,
}
