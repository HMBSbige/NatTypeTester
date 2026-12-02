namespace STUN.Proxy;

/// <summary>
/// The exception that is thrown when the STUN server, rather than a proxy on the way, refuses a TCP connection.
/// </summary>
public sealed class StunServerRefusedException : IOException
{
	public StunServerRefusedException()
	{
	}

	public StunServerRefusedException(string? message) : base(message)
	{
	}

	public StunServerRefusedException(string? message, Exception? innerException) : base(message, innerException)
	{
	}
}
