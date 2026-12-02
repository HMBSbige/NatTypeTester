namespace NatTypeTester.Domain.Shared.Stun;

public enum FilteringBehavior
{
	Unknown,
	UnsupportedServer,
	EndpointIndependent,
	AddressDependent,
	AddressAndPortDependent,
	// 过滤行为只对 UDP 有意义
	None
}
