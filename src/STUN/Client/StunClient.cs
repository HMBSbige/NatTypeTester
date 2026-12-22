using STUN.Enums;
using STUN.StunResult;
using System.Net;

namespace STUN.Client;

/// <summary>Runs one discovery at a time and owns its proxy, including any wrapped proxies.</summary>
public abstract class StunClient : IAsyncDisposable
{
	private enum State
	{
		Idle,
		Running,
		Disposed
	}

	private State _state;

	private protected StunClient(StunTransport transport)
	{
		Transport = transport;
	}

	/// <summary>Gets the transport required by discoveries on this client. TLS uses <see cref="StunTransport.Tcp"/>.</summary>
	public StunTransport Transport { get; }

	internal TimeProvider TimeProvider { get; init; } = TimeProvider.System;

	/// <summary>The response timeout per request. Defaults to three seconds.</summary>
	/// <remarks>
	/// Unrelated messages and retransmissions do not restart the deadline. TCP includes the request write.
	/// UDP applies the same limit separately to proxy setup, the initial send (including DTLS negotiation), and the response.
	/// </remarks>
	public TimeSpan ReceiveTimeout { get; init; } = TimeSpan.FromSeconds(3);

	/// <summary>Runs a STUN Binding test and optionally discovers NAT behavior.</summary>
	/// <param name="server">The primary STUN endpoint. Mapping and filtering require RFC 5780 support.</param>
	/// <param name="test">The default runs filtering before mapping on plain UDP and skips filtering on other transports.</param>
	/// <param name="options">Credentials and fingerprint settings, or <see langword="null"/> for the defaults.</param>
	/// <param name="progress">Receives the initial result and each change to it.</param>
	/// <param name="cancellationToken">Cancels the entire discovery.</param>
	/// <returns>The final test results, including the mapped endpoint if Binding succeeded.</returns>
	/// <remarks>Request timeouts and TCP refusals by the STUN server count as missing replies, not proxy errors.</remarks>
	/// <exception cref="ArgumentNullException"><paramref name="server"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="test"/> is not a defined test.</exception>
	/// <exception cref="ArgumentException"><see cref="StunTest.Filtering"/> was requested over a transport other than plain UDP.</exception>
	/// <exception cref="InvalidOperationException">Another discovery is running.</exception>
	/// <exception cref="ObjectDisposedException">The client has been disposed.</exception>
	/// <exception cref="TimeoutException">Proxy setup timed out.</exception>
	/// <exception cref="System.Security.Authentication.AuthenticationException">STUN authentication or server certificate validation failed.</exception>
	/// <exception cref="OperationCanceledException">The caller canceled the discovery.</exception>
	public ValueTask<StunResult5389> QueryAsync(IPEndPoint server, StunTest test = StunTest.Query, StunClientOptions? options = null, IProgress<StunResult5389>? progress = null, CancellationToken cancellationToken = default)
	{
		return RunAsync(new Stun5389NatBehaviorDiscovery(server, test, options, Transport), progress, cancellationToken);
	}

	/// <summary>Drives a discovery by delivering replies and transaction timeouts until no request remains.</summary>
	/// <typeparam name="TResult">The result type produced by the discovery.</typeparam>
	/// <param name="discovery">The discovery to advance from its current request.</param>
	/// <param name="progress">Receives the initial result and each change detected by the default equality comparer.</param>
	/// <param name="cancellationToken">Cancels the entire discovery.</param>
	/// <returns>The final result. If discovery is already complete, no network I/O is performed.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="discovery"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The discovery requires a different transport.</exception>
	/// <exception cref="InvalidOperationException">Another discovery is running.</exception>
	/// <exception cref="ObjectDisposedException">The client has been disposed.</exception>
	/// <exception cref="TimeoutException">Proxy setup timed out.</exception>
	/// <exception cref="System.Security.Authentication.AuthenticationException">STUN authentication or server certificate validation failed.</exception>
	/// <exception cref="OperationCanceledException">The caller canceled the discovery.</exception>
	public async ValueTask<TResult> RunAsync<TResult>(IStunDiscovery<TResult> discovery, IProgress<TResult>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(discovery);
		if (discovery.Transport != Transport)
		{
			throw new ArgumentException("The discovery and the client must use the same transport.", nameof(discovery));
		}

		cancellationToken.ThrowIfCancellationRequested();
		ObjectDisposedException.ThrowIf(!TryEnter(State.Running), this);
		try
		{
			progress?.Report(discovery.Result);
			return discovery.Request is null ? discovery.Result : await RunCoreAsync(discovery, progress, cancellationToken);
		}
		finally
		{
			Interlocked.Exchange(ref _state, State.Idle);
		}
	}

	private protected abstract ValueTask<TResult> RunCoreAsync<TResult>(IStunDiscovery<TResult> discovery, IProgress<TResult>? progress, CancellationToken cancellationToken);

	private protected static void ReportChange<TResult>(IProgress<TResult>? progress, TResult previous, TResult current)
	{
		if (progress is not null && !EqualityComparer<TResult>.Default.Equals(previous, current))
		{
			progress.Report(current);
		}
	}

	/// <summary>Disposes the proxy chain and prevents further discoveries.</summary>
	/// <exception cref="InvalidOperationException">A discovery is still running.</exception>
	public ValueTask DisposeAsync()
	{
		if (!TryEnter(State.Disposed))
		{
			return default;
		}

		GC.SuppressFinalize(this);
		return DisposeProxyAsync();
	}

	private protected abstract ValueTask DisposeProxyAsync();

	// CreateLinkedTokenSource cannot select the clock used by CancelAfter.
	private protected sealed class Deadline : CancellationTokenSource
	{
		private readonly CancellationTokenRegistration _registration;

		public Deadline(TimeProvider timeProvider, CancellationToken cancellationToken) : base(Timeout.InfiniteTimeSpan, timeProvider)
		{
			_registration = cancellationToken.UnsafeRegister(static state => ((Deadline)state!).Cancel(), this);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_registration.Dispose();
			}

			base.Dispose(disposing);
		}
	}

	private bool TryEnter(State next)
	{
		State previous = Interlocked.CompareExchange(ref _state, next, State.Idle);
		if (previous is State.Running)
		{
			throw new InvalidOperationException("Wait for the current discovery to finish before reusing or disposing the client.");
		}

		return previous is State.Idle;
	}
}
