namespace NatTypeTester.Domain.Shared.Stun;

public enum MappingBehavior
{
	Unknown,
	UnsupportedServer,
	Direct,
	EndpointIndependent,
	AddressDependent,
	AddressAndPortDependent,
	Fail
}
