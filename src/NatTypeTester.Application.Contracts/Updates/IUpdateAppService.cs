namespace NatTypeTester.Application.Contracts.Updates;

public interface IUpdateAppService
{
	string CurrentVersion { get; }

	Task<UpdateCheckResult> CheckForUpdateAsync(UpdateCheckInput input, CancellationToken cancellationToken = default);

	// 关闭了自动检查、距上次检查不到设置的间隔或检查失败时返回 null；自动检查失败不打扰用户，下次到期再查
	Task<UpdateCheckResult?> CheckIfDueAsync(UpdateCheckInput input, CancellationToken cancellationToken = default);
}
