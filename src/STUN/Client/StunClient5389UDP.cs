using STUN.Proxy;
using STUN.StunResult;
using System.Net;

namespace STUN.Client;

/// <summary>
/// A UDP-based STUN client implementing RFC 5389/5780 NAT behavior discovery,
/// supporting binding, mapping behavior, and filtering behavior tests.
/// </summary>
/// <remarks>
/// Each test connects the proxy first and closes it at the end.
/// </remarks>
/// <param name="server">The STUN server to test against.</param>
/// <param name="proxy">The proxy to send through, which stays the caller's to dispose.</param>
public sealed class StunClient5389UDP(IPEndPoint server, IUdpProxy proxy) : IStunClient5389
{
	private readonly bool _ownsProxy;

	/// <summary>
	/// Creates a client that sends from <paramref name="local"/> through a socket it owns.
	/// </summary>
	public StunClient5389UDP(IPEndPoint server, IPEndPoint local) : this(server, new NoneUdpProxy(local))
	{
		_ownsProxy = true;
	}

	/// <summary>
	/// The time to wait for each response.
	/// </summary>
	/// <remarks>
	/// Connecting the proxy and sending each request are each limited to the same duration, timed separately,
	/// which also bounds the handshake when the proxy is a <see cref="DtlsProxy"/>.
	/// </remarks>
	public TimeSpan ReceiveTimeout { get; init; } = TimeSpan.FromSeconds(3);

	/// <inheritdoc />
	public ValueTask<StunResult5389> QueryAsync(IProgress<StunResult5389>? progress = null, CancellationToken cancellationToken = default)
	{
		Stun5389NatBehaviorDiscovery discovery = new(server);
		return proxy.RunDiscoveryAsync(discovery, discovery.CreateQuery(), ReceiveTimeout, progress, cancellationToken);
	}

	/// <inheritdoc />
	public ValueTask<StunResult5389> BindingTestAsync(IProgress<StunResult5389>? progress = null, CancellationToken cancellationToken = default)
	{
		Stun5389NatBehaviorDiscovery discovery = new(server);
		return proxy.RunDiscoveryAsync(discovery, discovery.CreateBindingTest(), ReceiveTimeout, progress, cancellationToken);
	}

	/// <inheritdoc />
	public ValueTask<StunResult5389> MappingBehaviorTestAsync(IProgress<StunResult5389>? progress = null, CancellationToken cancellationToken = default)
	{
		Stun5389NatBehaviorDiscovery discovery = new(server);
		return proxy.RunDiscoveryAsync(discovery, discovery.CreateMappingBehaviorTest(), ReceiveTimeout, progress, cancellationToken);
	}

	/// <summary>
	/// Performs a NAT filtering behavior test as defined in RFC 5780.
	/// <paramref name="progress"/> receives the result when the test starts and after each response or timeout.
	/// </summary>
	public ValueTask<StunResult5389> FilteringBehaviorTestAsync(IProgress<StunResult5389>? progress = null, CancellationToken cancellationToken = default)
	{
		Stun5389NatBehaviorDiscovery discovery = new(server);
		return proxy.RunDiscoveryAsync(discovery, discovery.CreateFilteringBehaviorTest(), ReceiveTimeout, progress, cancellationToken);
	}

	/// <inheritdoc />
	public ValueTask DisposeAsync()
	{
		return _ownsProxy ? proxy.DisposeAsync() : default;
	}
}
