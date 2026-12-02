namespace NatTypeTester.Domain.Configuration;

public interface IAppConfigReader
{
	// 返回当前快照：之后的更新换上新的实例，不改动已经返回的这一份；要读最新值就重新取
	ValueTask<AppConfig> GetAsync(CancellationToken cancellationToken = default);
}
