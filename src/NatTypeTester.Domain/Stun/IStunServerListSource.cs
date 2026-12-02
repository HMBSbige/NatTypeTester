namespace NatTypeTester.Domain.Stun;

// 返回未经校验的原始行
public interface IStunServerListSource
{
	ValueTask<IReadOnlyList<string>> DownloadLinesAsync(Uri address, ProxySettings? proxy, CancellationToken cancellationToken);

	ValueTask<IReadOnlyList<string>> ReadFileLinesAsync(string path, CancellationToken cancellationToken);
}
