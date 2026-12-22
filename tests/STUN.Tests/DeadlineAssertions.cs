using Microsoft.Extensions.Time.Testing;

namespace STUN.Tests;

internal static class DeadlineAssertions
{
	public static async Task AssertCanceledAtAsync(this FakeTimeProvider time, TimeSpan elapsed, CancellationToken operation)
	{
		// Check the token synchronously at the boundary, not the scheduling of the awaiting task.
		time.SetUtcNow(time.Start + elapsed - TimeSpan.FromMilliseconds(1));
		await Assert.That(operation.IsCancellationRequested).IsFalse();
		time.Advance(TimeSpan.FromMilliseconds(1));
		await Assert.That(operation.IsCancellationRequested).IsTrue();
	}
}
