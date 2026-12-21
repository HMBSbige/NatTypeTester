using STUN.Enums;
using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace STUN;

internal static class StunEndpoints
{
	public static bool IsAlternate(IPEndPoint primary, [NotNullWhen(true)] IPEndPoint? other)
	{
		return other is { Port: > 0 } && other.AddressFamily == primary.AddressFamily
			&& !other.Address.Equals(primary.Address) && other.Port != primary.Port;
	}

	public static IPEndPoint Change(IPEndPoint primary, IPEndPoint other, StunChange change)
	{
		return change switch
		{
			StunChange.Ip => new IPEndPoint(other.Address, primary.Port),
			StunChange.Port => new IPEndPoint(primary.Address, other.Port),
			StunChange.Ip | StunChange.Port => other,
			_ => primary
		};
	}
}
