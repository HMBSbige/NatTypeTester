using UpdateChecker;
using IUpdateChecker = NatTypeTester.Domain.Updates.IUpdateChecker;

namespace NatTypeTester.Infrastructure.Updates;

internal sealed class GitHubUpdateChecker(ProxiedHttpClientFactory httpClientFactory) : IUpdateChecker
{
	private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

	public async ValueTask<UpdateCheck> CheckAsync(string currentVersion, bool includePreRelease, ProxySettings? proxy, CancellationToken cancellationToken)
	{
		using HttpClient httpClient = httpClientFactory.Create(proxy);
		httpClient.Timeout = RequestTimeout;
		// GitHub API 拒绝不带 User-Agent 的请求
		httpClient.DefaultRequestHeaders.UserAgent.TryParseAdd(AppConsts.Name);

		GitHubReleasesUpdateChecker checker = new
		(
			new GitHubReleasesUpdateCheckerOptions
			{
				Owner = AppConsts.Author,
				Repo = AppConsts.Repository,
				IsPreRelease = includePreRelease,
				CurrentVersion = currentVersion
			}
		);

		bool hasUpdate = await checker.CheckAsync(httpClient, cancellationToken);

		return new UpdateCheck(hasUpdate, checker.LatestVersion);
	}
}
