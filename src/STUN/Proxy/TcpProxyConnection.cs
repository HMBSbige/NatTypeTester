using System.IO.Pipelines;
using System.Net;

namespace STUN.Proxy;

/// <summary>
/// A connection that an <see cref="ITcpProxy"/> opened. Disposing it disposes <paramref name="owner"/>, which closes <paramref name="transport"/>.
/// </summary>
public sealed class TcpProxyConnection(IDuplexPipe transport, IPEndPoint localEndPoint, IAsyncDisposable owner) : IAsyncDisposable
{
	/// <summary>
	/// The pipe that carries the STUN messages.
	/// </summary>
	public IDuplexPipe Transport { get; } = transport;

	/// <summary>
	/// The local endpoint of the underlying TCP connection, the one to the proxy server when there is one.
	/// </summary>
	public IPEndPoint LocalEndPoint { get; } = localEndPoint;

	/// <inheritdoc />
	public ValueTask DisposeAsync()
	{
		return owner.DisposeAsync();
	}
}
