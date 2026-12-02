namespace STUN.Enums;

/// <summary>
/// STUN message type.
/// </summary>
/// <remarks>
/// https://datatracker.ietf.org/doc/html/rfc5389#section-6
/// </remarks>
public enum StunMessageType : ushort
{
	BindingRequest = Class.Request | Method.Binding,

	BindingResponse = Class.SuccessResponse | Method.Binding,

	BindingErrorResponse = Class.ErrorResponse | Method.Binding,

	SharedSecretRequest = Class.Request | Method.SharedSecret,

	SharedSecretResponse = Class.SuccessResponse | Method.SharedSecret,

	SharedSecretErrorResponse = Class.ErrorResponse | Method.SharedSecret,
}
