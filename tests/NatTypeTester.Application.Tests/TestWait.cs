namespace NatTypeTester.Application.Tests;

// 被测代码按假时钟计时，这里只能用真实时间
internal static class TestWait
{
	private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

	public static async Task UntilAsync(Func<bool> condition, string because, CancellationToken cancellationToken)
	{
		using CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		source.CancelAfter(Timeout);
		using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(10));

		try
		{
			while (!condition())
			{
				await timer.WaitForNextTickAsync(source.Token);
			}
		}
		catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
		{
			throw new TimeoutException($"Timed out waiting until {because}.", exception);
		}
	}
}
