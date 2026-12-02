namespace NatTypeTester.Application.Tests.Fakes;

internal sealed class FakeStunServerListSource(params IReadOnlyList<string> lines) : IStunServerListSource
{
	public Uri? DownloadedAddress { get; private set; }

	public string? ReadPath { get; private set; }

	public ValueTask<IReadOnlyList<string>> DownloadLinesAsync(Uri address, ProxySettings? proxy, CancellationToken cancellationToken)
	{
		DownloadedAddress = address;
		return ValueTask.FromResult(lines);
	}

	public ValueTask<IReadOnlyList<string>> ReadFileLinesAsync(string path, CancellationToken cancellationToken)
	{
		ReadPath = path;
		return ValueTask.FromResult(lines);
	}
}
