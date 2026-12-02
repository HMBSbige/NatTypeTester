namespace NatTypeTester.Domain.Shared.Stun;

public enum NatType
{
	Unknown,
	UnsupportedServer,
	UdpBlocked,
	OpenInternet,
	SymmetricUdpFirewall,
	FullCone,
	RestrictedCone,
	PortRestrictedCone,
	Symmetric
}
