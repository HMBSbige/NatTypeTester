namespace NatTypeTester.Application.Contracts.Stun;

public interface IStunServerListAppService
{
	// 无效行被丢弃，重复项忽略大小写只保留第一个
	Task<IReadOnlyList<string>> LoadAsync(LoadStunServerListInput input, CancellationToken cancellationToken = default);

	// 返回列表中保存的形式：省略默认端口；无效时返回 null
	string? Normalize(string server);
}
