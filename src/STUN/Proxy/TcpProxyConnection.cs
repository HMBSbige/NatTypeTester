using System.IO.Pipelines;
using System.Net;

namespace STUN.Proxy;

/// <summary>Represents an established stream connection to a STUN server.</summary>
/// <param name="transport">The pipe carrying STUN messages.</param>
/// <param name="localEndPoint">The actual local endpoint after connecting.</param>
/// <param name="owner">The resource responsible for releasing the pipe and underlying connection.</param>
public sealed class TcpProxyConnection(IDuplexPipe transport, IPEndPoint localEndPoint, IAsyncDisposable owner) : IAsyncDisposable
{
	/// <summary>Gets the pipe for writing STUN requests and reading replies.</summary>
	public IDuplexPipe Transport { get; } = transport;

	/// <summary>Gets the client socket's local endpoint, which for SOCKS5 is on the connection to the proxy.</summary>
	public IPEndPoint LocalEndPoint { get; } = localEndPoint;

	/// <summary>Disposes the supplied owner to release the pipe and connection.</summary>
	public ValueTask DisposeAsync()
	{
		return owner.DisposeAsync();
	}
}
