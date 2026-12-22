using System.Threading.Channels;

namespace STUN.Tests;

internal sealed class ObservingUdpProxy(IUdpProxy inner) : DelegatingUdpProxy(inner)
{
	private readonly Channel<CancellationToken> _receives = Channel.CreateUnbounded<CancellationToken>();

	public CancellationToken Sending { get; private set; }

	public override ValueTask SendToAsync(ReadOnlyMemory<byte> datagram, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		Sending = cancellationToken;
		return base.SendToAsync(datagram, remote, cancellationToken);
	}

	// A request on the wire does not imply the client has armed the receive deadline.
	public ValueTask<CancellationToken> WaitForReceiveAsync(CancellationToken cancellationToken)
	{
		return _receives.Reader.ReadAsync(cancellationToken);
	}

	public override ValueTask<UdpProxyReceiveResult?> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		ValueTask<UdpProxyReceiveResult?> receive = base.ReceiveFromAsync(buffer, cancellationToken);
		_receives.Writer.TryWrite(cancellationToken);
		return receive;
	}

	public override ValueTask CloseAsync(CancellationToken cancellationToken = default)
	{
		_receives.Writer.TryComplete();
		return base.CloseAsync(cancellationToken);
	}
}
