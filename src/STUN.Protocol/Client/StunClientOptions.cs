namespace STUN.Client;

/// <summary>Configures authentication and fingerprint checks for a discovery.</summary>
public sealed class StunClientOptions
{
	/// <summary>Credentials for STUN message authentication, or <see langword="null"/> for unauthenticated requests.</summary>
	public StunCredential? Credential { get; init; }

	/// <summary>Sends FINGERPRINT and requires it in replies. A fingerprint is always checked when present.</summary>
	public bool Fingerprint { get; init; }
}
