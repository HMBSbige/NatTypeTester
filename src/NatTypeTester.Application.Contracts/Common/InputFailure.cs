namespace NatTypeTester.Application.Contracts.Common;

public closed record InputFailure : ILocalizedFailure
{
	public sealed record InvalidStunServer : InputFailure;

	public sealed record InvalidLocalEndPoint : InputFailure;

	public sealed record InvalidProxyAddress : InputFailure;

	public sealed record FilteringRequiresUdp : InputFailure;

	public string DisplayText => this switch
	{
		InvalidStunServer => NatTypeTesterLanguage.Current.WrongStunServer,
		InvalidLocalEndPoint => NatTypeTesterLanguage.Current.InvalidLocalEndPoint,
		InvalidProxyAddress => NatTypeTesterLanguage.Current.UnknownProxyAddress,
		FilteringRequiresUdp => NatTypeTesterLanguage.Current.FilteringRequiresUdp
	};
}
