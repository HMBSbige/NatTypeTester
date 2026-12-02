using NuGet.Versioning;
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
				CurrentVersion = currentVersion,
				VersionScheme = new NuGetVersionScheme()
			}
		);

		bool hasUpdate = await checker.CheckAsync(httpClient, cancellationToken);

		return new UpdateCheck(hasUpdate, checker.LatestVersion);
	}

	// 调用方传入的当前版本已按 NuGet 规范化，发布页的标签要按同样的规则规范化才能比较
	private sealed class NuGetVersionScheme : IVersionScheme
	{
		public bool TryParse(string value, out string version)
		{
			if (NuGetVersion.TryParse(value, out NuGetVersion? parsed))
			{
				version = parsed.ToNormalizedString();
				return true;
			}

			version = string.Empty;
			return false;
		}

		public int Compare(string x, string y)
		{
			return NuGetVersion.Parse(x).CompareTo(NuGetVersion.Parse(y));
		}
	}
}
