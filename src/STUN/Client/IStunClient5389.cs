using STUN.StunResult;

namespace STUN.Client;

/// <summary>
/// Represents a STUN client implementing RFC 5389/5780 NAT behavior discovery tests.
/// </summary>
/// <remarks>
/// A request that gets no response in time counts as unanswered, while canceling a test throws <see cref="OperationCanceledException"/>.
/// Failing to connect the proxy within the timeout throws <see cref="TimeoutException"/>.
/// Each test reports its result to the given progress when it starts and after each response or timeout.
/// </remarks>
public interface IStunClient5389 : IAsyncDisposable
{
	/// <summary>
	/// Performs a full STUN query to discover NAT characteristics.
	/// </summary>
	ValueTask<StunResult5389> QueryAsync(IProgress<StunResult5389>? progress = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// Performs a STUN binding test to determine the public endpoint.
	/// </summary>
	ValueTask<StunResult5389> BindingTestAsync(IProgress<StunResult5389>? progress = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// Performs a NAT mapping behavior test as defined in RFC 5780.
	/// </summary>
	ValueTask<StunResult5389> MappingBehaviorTestAsync(IProgress<StunResult5389>? progress = null, CancellationToken cancellationToken = default);
}
