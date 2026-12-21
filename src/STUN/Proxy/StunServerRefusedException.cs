namespace STUN.Proxy;

/// <summary>The STUN server refused the connection, not an intermediate proxy.</summary>
public sealed class StunServerRefusedException : IOException
{
	/// <summary>Creates a refusal exception with the default message.</summary>
	public StunServerRefusedException()
	{
	}

	/// <summary>Creates a refusal exception with a custom message.</summary>
	/// <param name="message">A description of the refusal.</param>
	public StunServerRefusedException(string? message) : base(message)
	{
	}

	/// <summary>Creates a refusal exception that preserves the underlying error.</summary>
	/// <param name="message">A description of the refusal.</param>
	/// <param name="innerException">The socket or proxy error reporting the refusal.</param>
	public StunServerRefusedException(string? message, Exception? innerException) : base(message, innerException)
	{
	}
}
