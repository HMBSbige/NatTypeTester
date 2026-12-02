using STUN.Messages;
using STUN.Proxy;
using System.Buffers;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace STUN.Client;

internal static class UdpProxyExtensions
{
	/// <summary>
	/// Connects <paramref name="proxy"/>, runs <paramref name="discovery"/> from <paramref name="action"/> over it, then closes it.
	/// Connecting, and sending and receiving each request, are each limited to <paramref name="timeout"/>.
	/// </summary>
	public static async ValueTask<TResult> RunDiscoveryAsync<TResult>(this IUdpProxy proxy, IStunDiscovery<TResult> discovery, StunDiscoveryAction action, TimeSpan timeout, IProgress<TResult>? progress, CancellationToken cancellationToken)
	{
		using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
		{
			cts.CancelAfter(timeout);

			try
			{
				await proxy.ConnectAsync(cts.Token);
			}
			catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
			{
				// 连不上代理时测试没有结论，不能像请求超时那样当作无响应，也不能让调用方误当成取消
				throw new TimeoutException(@"Connecting the proxy timed out.", ex);
			}
		}

		try
		{
			return await StunDiscoveryRunner.RunAsync(discovery, action, static (action, state, cancellationToken) => state.Proxy.RequestAsync(action.Message, action.SendTo, state.Timeout, cancellationToken), (Proxy: proxy, Timeout: timeout), progress, cancellationToken);
		}
		finally
		{
			// 已取消的令牌会让 DTLS 的 close_notify 直接失败
			await proxy.CloseAsync(CancellationToken.None);
		}
	}

	private static async ValueTask<StunResponse?> RequestAsync(this IUdpProxy proxy, StunMessage5389 request, IPEndPoint remote, TimeSpan timeout, CancellationToken cancellationToken)
	{
		byte[] buffer = ArrayPool<byte>.Shared.Rent(0x10000);

		try
		{
			int length = request.WriteTo(buffer);

			using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

			// DTLS 代理在发送时握手，发送也要计时
			cts.CancelAfter(timeout);
			await proxy.SendToAsync(buffer.AsMemory(0, length), remote, cts.Token);

			// 再次调用 CancelAfter 会重新计时；接收只计时这一次，跳过的数据报不会延长等待
			cts.CancelAfter(timeout);
			return await ReceiveResponseAsync(proxy, buffer, request, cts.Token);
		}
		catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
		{
			// 只有超时算作无响应；调用方取消时测试没有结论，异常原样抛出
			Debug.WriteLine(ex);
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(buffer);
		}

		return default;
	}

	private static async ValueTask<StunResponse> ReceiveResponseAsync(IUdpProxy proxy, byte[] buffer, StunMessage5389 request, CancellationToken cancellationToken)
	{
		while (true)
		{
			cancellationToken.ThrowIfCancellationRequested();

			UdpProxyReceiveResult result;

			try
			{
				result = await proxy.ReceiveFromAsync(buffer, cancellationToken);
			}
			catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionReset)
			{
				// Windows 上之前某个数据报引发的 ICMP 端口不可达，与跳过的数据报一样处理
				Debug.WriteLine(ex);
				continue;
			}

			if (StunMessage5389.TryParse(buffer.AsSpan(0, result.ReceivedBytes), out StunMessage5389? response) && response.IsSameTransaction(request))
			{
				return new StunResponse(response, result.Remote, result.Local);
			}
		}
	}
}
