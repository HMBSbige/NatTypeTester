namespace NatTypeTester.Application.Contracts.Network;

public interface ILocalEndPointService
{
	IReadOnlyList<string> GetLocalEndPoints();
}
