namespace STUN.Tests;

/// <summary>
/// Starts each receive only once <paramref name="server"/> has sent a response, as when a response arrives before the client gets to receive it.
/// </summary>
internal sealed class LateReceiveProxy(IUdpProxy inner, UdpStunServer server) : DelegatingUdpProxy(inner)
{
	private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

	public override async ValueTask<UdpProxyReceiveResult?> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		while (server.ResponseCount is 0)
		{
			await Task.Delay(PollInterval, cancellationToken);
		}

		// Leaves time for the response to reach the client socket after the server's send returns
		await Task.Delay(PollInterval, cancellationToken);

		return await base.ReceiveFromAsync(buffer, cancellationToken);
	}
}
