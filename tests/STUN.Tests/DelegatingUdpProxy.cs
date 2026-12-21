namespace STUN.Tests;

internal abstract class DelegatingUdpProxy(IUdpProxy inner) : IUdpProxy
{
	public StunTransport Transport => inner.Transport;

	public virtual ValueTask ConnectAsync(CancellationToken cancellationToken = default)
	{
		return inner.ConnectAsync(cancellationToken);
	}

	public virtual ValueTask CloseAsync(CancellationToken cancellationToken = default)
	{
		return inner.CloseAsync(cancellationToken);
	}

	public virtual ValueTask SendToAsync(ReadOnlyMemory<byte> datagram, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		return inner.SendToAsync(datagram, remote, cancellationToken);
	}

	public virtual ValueTask<UdpProxyReceiveResult?> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		return inner.ReceiveFromAsync(buffer, cancellationToken);
	}

	public virtual ValueTask DisposeAsync()
	{
		return inner.DisposeAsync();
	}
}
