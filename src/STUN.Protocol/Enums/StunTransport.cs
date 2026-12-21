namespace STUN.Enums;

/// <summary>The transport whose framing and transaction rules apply to STUN messages.</summary>
public enum StunTransport
{
	/// <summary>UDP datagrams, which support filtering discovery.</summary>
	Udp,

	/// <summary>A TCP stream, with or without TLS.</summary>
	Tcp,

	/// <summary>DTLS-protected datagrams, which exclude classic STUN and filtering discovery.</summary>
	Dtls
}
