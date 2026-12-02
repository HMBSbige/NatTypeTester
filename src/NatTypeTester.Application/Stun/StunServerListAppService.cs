using System.Diagnostics.CodeAnalysis;

namespace NatTypeTester.Application.Stun;

internal sealed class StunServerListAppService(IStunServerListSource source) : IStunServerListAppService
{
	public async Task<IReadOnlyList<string>> LoadAsync(LoadStunServerListInput input, CancellationToken cancellationToken = default)
	{
		// 本地文件不经代理，代理设置无效时也能读取
		IReadOnlyList<string> lines = TryGetRemoteAddress(input.Uri, out Uri? address)
			? await source.DownloadLinesAsync(address, InputParser.ToProxySettings(input.Proxy), cancellationToken)
			: await source.ReadFileLinesAsync(input.Uri, cancellationToken);

		return [.. lines.Select(Normalize).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];
	}

	public string? Normalize(string server)
	{
		return HostEndpoint.TryParse(server.Trim(), StunConsts.DefaultPort, out HostEndpoint? endpoint) ? endpoint.ToString(StunConsts.DefaultPort) : null;
	}

	private static bool TryGetRemoteAddress(string uri, [NotNullWhen(true)] out Uri? address)
	{
		if (Uri.TryCreate(uri, UriKind.Absolute, out address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps))
		{
			return true;
		}

		address = null;
		return false;
	}
}
