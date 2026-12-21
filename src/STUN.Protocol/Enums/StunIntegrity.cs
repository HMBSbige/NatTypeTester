namespace STUN.Enums;

/// <summary>Message integrity attributes used to authenticate a STUN message.</summary>
[Flags]
public enum StunIntegrity
{
	/// <summary>No message integrity attribute.</summary>
	None = 0,

	/// <summary>MESSAGE-INTEGRITY using HMAC-SHA1.</summary>
	Sha1 = 1,

	/// <summary>MESSAGE-INTEGRITY-SHA256 using HMAC-SHA256.</summary>
	Sha256 = 2,

	/// <summary>Both integrity attributes in the same message.</summary>
	Both = Sha1 | Sha256,
}
