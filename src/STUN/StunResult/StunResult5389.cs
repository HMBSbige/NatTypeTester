using STUN.Enums;
using System.Net;

namespace STUN.StunResult;

/// <summary>
/// Represents the result of a STUN NAT behavior discovery test as defined in RFC 5389/5780.
/// Includes mapping behavior, filtering behavior, and binding test outcomes.
/// </summary>
public sealed record StunResult5389 : StunResult
{
	/// <summary>
	/// The alternate server endpoint (OTHER-ADDRESS) reported by the STUN server.
	/// </summary>
	public IPEndPoint? OtherEndPoint { get; init; }

	public BindingTestResult BindingTestResult { get; init; } = BindingTestResult.Unknown;

	/// <summary>
	/// The NAT mapping behavior as defined in RFC 5780.
	/// </summary>
	public MappingBehavior MappingBehavior { get; init; } = MappingBehavior.Unknown;

	/// <summary>
	/// The NAT filtering behavior as defined in RFC 5780.
	/// </summary>
	public FilteringBehavior FilteringBehavior { get; init; } = FilteringBehavior.Unknown;
}
