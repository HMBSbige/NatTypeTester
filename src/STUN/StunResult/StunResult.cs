using System.Net;

namespace STUN.StunResult;

/// <summary>
/// Base record for STUN test results, containing the mapped public endpoint and the local endpoint used for the test.
/// </summary>
public abstract record StunResult
{
	/// <summary>
	/// The public endpoint (mapped address) as observed by the STUN server.
	/// </summary>
	public IPEndPoint? PublicEndPoint { get; init; }

	/// <summary>
	/// The local endpoint used to send the STUN request.
	/// </summary>
	public IPEndPoint? LocalEndPoint { get; init; }
}
