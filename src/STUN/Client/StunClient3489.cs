using STUN.Proxy;
using STUN.StunResult;
using System.Net;

namespace STUN.Client;

/// <summary>
/// A UDP-based STUN client implementing the classic NAT type discovery algorithm defined in RFC 3489.
/// </summary>
/// <remarks>
/// A request that gets no response within <see cref="ReceiveTimeout"/> counts as unanswered, while canceling a query throws <see cref="OperationCanceledException"/>.
/// Failing to connect the proxy within the timeout throws <see cref="TimeoutException"/>.
/// </remarks>
/// <param name="server">The STUN server to test against.</param>
/// <param name="proxy">The proxy to send through, which stays the caller's to dispose.</param>
public sealed class StunClient3489(IPEndPoint server, IUdpProxy proxy) : IAsyncDisposable
{
	private readonly bool _ownsProxy;

	/// <summary>
	/// Creates a client that sends from <paramref name="local"/> through a socket it owns.
	/// </summary>
	public StunClient3489(IPEndPoint server, IPEndPoint local) : this(server, new NoneUdpProxy(local))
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

	/// <summary>
	/// Performs the RFC 3489 NAT type discovery, connecting the proxy first and closing it at the end.
	/// <paramref name="progress"/> receives the result when the query starts and after each response or timeout.
	/// </summary>
	public ValueTask<ClassicStunResult> QueryAsync(IProgress<ClassicStunResult>? progress = null, CancellationToken cancellationToken = default)
	{
		Stun3489NatTypeDiscovery discovery = new(server);
		return proxy.RunDiscoveryAsync(discovery, discovery.CreateQuery(), ReceiveTimeout, progress, cancellationToken);
	}

	/// <inheritdoc />
	public ValueTask DisposeAsync()
	{
		return _ownsProxy ? proxy.DisposeAsync() : default;
	}
}
