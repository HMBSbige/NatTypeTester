namespace NatTypeTester.Infrastructure.Stun;

internal sealed class StunServerListSource(ProxiedHttpClientFactory httpClientFactory) : IStunServerListSource
{
	public async ValueTask<IReadOnlyList<string>> DownloadLinesAsync(Uri address, ProxySettings? proxy, CancellationToken cancellationToken)
	{
		using HttpClient httpClient = httpClientFactory.Create(proxy);
		string content = await httpClient.GetStringAsync(address, cancellationToken);

		return content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
	}

	public async ValueTask<IReadOnlyList<string>> ReadFileLinesAsync(string path, CancellationToken cancellationToken)
	{
		return await File.ReadAllLinesAsync(path, cancellationToken);
	}
}
