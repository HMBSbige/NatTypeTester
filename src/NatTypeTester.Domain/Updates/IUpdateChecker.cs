namespace NatTypeTester.Domain.Updates;

public interface IUpdateChecker
{
	ValueTask<UpdateCheck> CheckAsync(string currentVersion, bool includePreRelease, ProxySettings? proxy, CancellationToken cancellationToken);
}
