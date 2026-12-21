namespace STUN.Tests;

/// <summary>
/// Simulates a Windows socket that keeps SIO_UDP_CONNRESET enabled,
/// where ICMP port unreachable caused by an earlier datagram fails the next receive.
/// </summary>
internal sealed class ConnectionResetOnceProxy(IUdpProxy inner) : DelegatingUdpProxy(inner)
{
	private bool _resetPending = true;

	public override ValueTask<UdpProxyReceiveResult?> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		if (_resetPending)
		{
			_resetPending = false;
			return ValueTask.FromException<UdpProxyReceiveResult?>(new SocketException((int)SocketError.ConnectionReset));
		}

		return base.ReceiveFromAsync(buffer, cancellationToken);
	}
}
