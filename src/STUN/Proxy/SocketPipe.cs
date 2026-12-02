using System.IO.Pipelines;
using System.Net;
using System.Net.Sockets;

namespace STUN.Proxy;

/// <summary>
/// A pipe over a TCP connection that it owns.
/// </summary>
internal sealed class SocketPipe : IDuplexPipe, IAsyncDisposable
{
	private readonly Socket _socket;

	private SocketPipe(Socket socket)
	{
		_socket = socket;
		LocalEndPoint = socket.GetLocalEndPoint();

		// 流不拥有 socket，因为它释放 socket 前会先 shutdown 发出 FIN
		NetworkStream stream = new(socket);
		Input = PipeReader.Create(stream);
		Output = PipeWriter.Create(stream);
	}

	public PipeReader Input { get; }

	public PipeWriter Output { get; }

	public IPEndPoint LocalEndPoint { get; }

	public static async ValueTask<SocketPipe> ConnectAsync(IPEndPoint local, IPEndPoint remote, CancellationToken cancellationToken)
	{
		Socket socket = new(local.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

		try
		{
			socket.Bind(local);
			await socket.ConnectAsync(remote, cancellationToken);
			return new SocketPipe(socket);
		}
		catch
		{
			socket.Dispose();
			throw;
		}
	}

	public TcpProxyConnection ToConnection()
	{
		return new TcpProxyConnection(this, LocalEndPoint, this);
	}

	public async ValueTask DisposeAsync()
	{
		await Input.CompleteAsync();
		// 发 RST 而不是 FIN，本地端口不进入 TIME_WAIT，下一个请求才能再绑定同一个本地端点
		_socket.Close(0);
	}
}
