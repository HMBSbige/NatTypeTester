using STUN.Enums;
using STUN.Messages;
using STUN.Proxy;
using STUN.StunResult;
using System.Buffers;
using System.Diagnostics;
using System.IO.Pipelines;
using System.Net;

namespace STUN.Client;

/// <summary>
/// A TCP-based STUN client implementing RFC 5389/5780 NAT behavior discovery.
/// Filtering behavior tests are not supported over TCP.
/// </summary>
/// <remarks>
/// A request to a STUN server that refuses the connection, which the proxy reports as <see cref="StunServerRefusedException"/>,
/// gets no response, as one to a closed UDP port does.
/// Other connection failures, such as an unreachable proxy or a failed TLS handshake, are thrown.
/// Without <paramref name="proxy"/>, the client connects directly from <paramref name="local"/>; a given proxy stays the caller's to dispose.
/// </remarks>
public sealed class StunClient5389TCP(IPEndPoint server, IPEndPoint local, ITcpProxy? proxy = null) : IStunClient5389
{
	/// <summary>
	/// The time allowed to establish each connection, including any proxy or TLS handshake.
	/// </summary>
	public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(3);

	/// <summary>
	/// The time allowed for each request once its connection is established, from sending it until the response arrives.
	/// </summary>
	/// <remarks>
	/// A request that times out counts as unanswered.
	/// </remarks>
	public TimeSpan ReceiveTimeout { get; init; } = TimeSpan.FromSeconds(3);

	private IPEndPoint _lastLocalEndPoint = local;

	private readonly ITcpProxy _proxy = proxy ?? new DirectTcpProxy();
	private readonly bool _ownsProxy = proxy is null;

	/// <inheritdoc />
	/// <remarks>
	/// Over TCP, a query is the mapping behavior test, whose last report and result have <see cref="FilteringBehavior.None"/>.
	/// </remarks>
	public async ValueTask<StunResult5389> QueryAsync(IProgress<StunResult5389>? progress = null, CancellationToken cancellationToken = default)
	{
		StunResult5389 mapping = await MappingBehaviorTestAsync(progress, cancellationToken);
		StunResult5389 result = mapping with { FilteringBehavior = FilteringBehavior.None };
		progress?.Report(result);
		return result;
	}

	/// <inheritdoc />
	public ValueTask<StunResult5389> MappingBehaviorTestAsync(IProgress<StunResult5389>? progress = null, CancellationToken cancellationToken = default)
	{
		Stun5389NatBehaviorDiscovery discovery = new(server);
		return RunAsync(discovery, discovery.CreateMappingBehaviorTest(), progress, cancellationToken);
	}

	/// <inheritdoc />
	public ValueTask<StunResult5389> BindingTestAsync(IProgress<StunResult5389>? progress = null, CancellationToken cancellationToken = default)
	{
		Stun5389NatBehaviorDiscovery discovery = new(server);
		return RunAsync(discovery, discovery.CreateBindingTest(), progress, cancellationToken);
	}

	private ValueTask<StunResult5389> RunAsync(Stun5389NatBehaviorDiscovery discovery, StunDiscoveryAction action, IProgress<StunResult5389>? progress, CancellationToken cancellationToken)
	{
		return StunDiscoveryRunner.RunAsync(discovery, action, static (action, client, cancellationToken) => client.RequestAsync(action.Message, action.SendTo, cancellationToken), this, progress, cancellationToken);
	}

	private async ValueTask<StunResponse?> RequestAsync(StunMessage5389 sendMessage, IPEndPoint remote, CancellationToken cancellationToken)
	{
		try
		{
			using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			cts.CancelAfter(ConnectTimeout);
			await using TcpProxyConnection connection = await _proxy.ConnectAsync(_lastLocalEndPoint, remote, cts.Token);

			// Calling CancelAfter again restarts the timer. Sending and the whole read loop share this one deadline,
			// so incoming data that never parses cannot extend it
			cts.CancelAfter(ReceiveTimeout);

			PipeWriter output = connection.Transport.Output;
			int length = sendMessage.WriteTo(output.GetSpan(sendMessage.Length));

			output.Advance(length);
			await output.FlushAsync(cts.Token);

			if (await ReadPipeAsync(connection.Transport.Input, cts.Token) is { } message && message.IsSameTransaction(sendMessage))
			{
				_lastLocalEndPoint = connection.LocalEndPoint;
				return new StunResponse(message, remote, connection.LocalEndPoint);
			}
		}
		catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
		{
			// Only a timeout counts as no response; a canceled test has no result, so the cancellation is thrown
			Debug.WriteLine(ex);
		}
		catch (StunServerRefusedException ex)
		{
			Debug.WriteLine(ex);
		}

		return default;

		static async ValueTask<StunMessage5389?> ReadPipeAsync(PipeReader reader, CancellationToken cancellationToken)
		{
			while (true)
			{
				ReadResult result = await reader.ReadAsync(cancellationToken);
				ReadOnlySequence<byte> buffer = result.Buffer;

				try
				{
					if (StunMessage5389.TryParse(ref buffer, out StunMessage5389? message))
					{
						return message;
					}

					if (result.IsCompleted)
					{
						return null;
					}
				}
				finally
				{
					reader.AdvanceTo(buffer.Start, buffer.End);
				}
			}
		}
	}

	/// <inheritdoc />
	public ValueTask DisposeAsync()
	{
		if (_ownsProxy)
		{
			_proxy.Dispose();
		}

		return default;
	}
}
