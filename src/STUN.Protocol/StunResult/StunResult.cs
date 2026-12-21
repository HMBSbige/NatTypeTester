using STUN.Enums;
using System.Net;

namespace STUN.StunResult;

/// <summary>A snapshot of the endpoints observed during STUN discovery.</summary>
public abstract record StunResult
{
	/// <summary>The client's mapped endpoint as seen by the server, or <see langword="null"/> if unavailable.</summary>
	public IPEndPoint? PublicEndPoint { get; init; }

	/// <summary>The local endpoint that received the initial Binding response, or <see langword="null"/> if none was received.</summary>
	public IPEndPoint? LocalEndPoint { get; init; }
}

/// <summary>The result of classic RFC 3489 NAT discovery over UDP.</summary>
public sealed record ClassicStunResult : StunResult
{
	/// <summary>The combined NAT and firewall classification inferred from the Binding tests.</summary>
	public NatType NatType { get; init; }
}

/// <summary>The result of a STUN Binding test and any requested RFC 5780 behavior tests.</summary>
public sealed record StunResult5389 : StunResult
{
	/// <summary>The OTHER-ADDRESS from the initial Binding response, or <see langword="null"/> if unavailable.</summary>
	public IPEndPoint? OtherEndPoint { get; init; }

	/// <summary>The outcome of the initial attempt to obtain the mapped endpoint.</summary>
	public BindingTestResult BindingTestResult { get; init; }

	/// <summary>How the mapped endpoint varies with the destination.</summary>
	public MappingBehavior MappingBehavior { get; init; }

	/// <summary>Which remote endpoints can send UDP packets through the mapping.</summary>
	public FilteringBehavior FilteringBehavior { get; init; }
}
