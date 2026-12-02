namespace NatTypeTester.Application.Tests.Fakes;

internal sealed class FakeUpdateChecker(Func<UpdateCheck> check) : IUpdateChecker
{
	private int _callCount;

	public int CallCount => Volatile.Read(ref _callCount);

	public ValueTask<UpdateCheck> CheckAsync(string currentVersion, bool includePreRelease, ProxySettings? proxy, CancellationToken cancellationToken)
	{
		Interlocked.Increment(ref _callCount);
		cancellationToken.ThrowIfCancellationRequested();

		return ValueTask.FromResult(check());
	}
}
