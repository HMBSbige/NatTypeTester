namespace NatTypeTester.Domain.Shared.Stun;

public sealed record ClassicNatResult
{
	public NatType NatType { get; init; }

	public IPEndPoint? PublicEndPoint { get; init; }

	public IPEndPoint? LocalEndPoint { get; init; }
}
