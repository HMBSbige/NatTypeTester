using STUN.Messages;

namespace STUN.Client;

internal static class StunDiscoveryRunner
{
	/// <summary>
	/// Sends <paramref name="action"/>, and each action that <paramref name="discovery"/> asks for next, with <paramref name="requestAsync"/>,
	/// reporting the result when the discovery starts and after each response or timeout.
	/// </summary>
	public static async ValueTask<TResult> RunAsync<TResult, TState>(IStunDiscovery<TResult> discovery, StunDiscoveryAction action, Func<StunDiscoveryAction, TState, CancellationToken, ValueTask<StunResponse?>> requestAsync, TState state, IProgress<TResult>? progress, CancellationToken cancellationToken)
	{
		progress?.Report(discovery.Result);

		StunDiscoveryAction? next = action;

		while (next is not null)
		{
			StunResponse? response = await requestAsync(next, state, cancellationToken);
			next = discovery.GotResponse(response);
			progress?.Report(discovery.Result);
		}

		return discovery.Result;
	}
}
