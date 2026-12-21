namespace STUN.Enums;

/// <summary>STUN attribute type codes from RFCs 3489, 5780, and 8489.</summary>
public enum AttributeType : ushort
{
	/// <summary>The client's IP address and port as seen by the server.</summary>
	MappedAddress = 0x0001,

	/// <summary>The requested destination for a classic STUN response.</summary>
	ResponseAddress = 0x0002,

	/// <summary>Flags requesting a different source IP address or port for the response.</summary>
	ChangeRequest = 0x0003,

	/// <summary>The server endpoint that sent the classic STUN response.</summary>
	SourceAddress = 0x0004,

	/// <summary>The server endpoint used when classic STUN changes both the source IP address and port.</summary>
	ChangedAddress = 0x0005,

	/// <summary>The username identifying the credentials used to authenticate the message.</summary>
	Username = 0x0006,

	/// <summary>The temporary password issued in a classic STUN Shared Secret response.</summary>
	Password = 0x0007,

	/// <summary>The HMAC-SHA1 authentication code for the message.</summary>
	MessageIntegrity = 0x0008,

	/// <summary>The numeric error code and its reason phrase.</summary>
	ErrorCode = 0x0009,

	/// <summary>The list of required attribute types the server did not recognize.</summary>
	UnknownAttribute = 0x000A,

	/// <summary>The endpoint identifying the requester when a classic STUN response is redirected.</summary>
	ReflectedFrom = 0x000B,

	/// <summary>The authentication realm for long-term credentials.</summary>
	Realm = 0x0014,

	/// <summary>A server-issued challenge value the client echoes when authenticating.</summary>
	Nonce = 0x0015,

	/// <summary>The HMAC-SHA256 authentication code for the message.</summary>
	MessageIntegritySha256 = 0x001C,

	/// <summary>The algorithm selected to derive the key from long-term credentials.</summary>
	PasswordAlgorithm = 0x001D,

	/// <summary>A hash of the username and realm sent in place of the username.</summary>
	UserHash = 0x001E,

	/// <summary>The client's mapped IP address and port in XOR-encoded form.</summary>
	XorMappedAddress = 0x0020,

	/// <summary>Extra bytes used to increase the message size for behavior discovery.</summary>
	Padding = 0x0026,

	/// <summary>The requested destination port for the UDP response.</summary>
	ResponsePort = 0x0027,

	/// <summary>The server's list of supported password algorithms in preference order.</summary>
	PasswordAlgorithms = 0x8002,

	/// <summary>The domain name for verifying the alternate server's TLS or DTLS certificate.</summary>
	AlternateDomain = 0x8003,

	/// <summary>A description of the software that sent the message.</summary>
	Software = 0x8022,

	/// <summary>The server endpoint to try after a redirect.</summary>
	AlternateServer = 0x8023,

	/// <summary>The CACHE-TIMEOUT code registered by RFC 5780 without a defined value format.</summary>
	CacheTimeout = 0x8027,

	/// <summary>A masked CRC-32 checksum used to distinguish STUN from other protocols.</summary>
	Fingerprint = 0x8028,

	/// <summary>The server endpoint that sent the RFC 5780 response.</summary>
	ResponseOrigin = 0x802B,

	/// <summary>The RFC 5780 server endpoint that differs from the request destination in both IP address and port.</summary>
	OtherAddress = 0x802C,
}
