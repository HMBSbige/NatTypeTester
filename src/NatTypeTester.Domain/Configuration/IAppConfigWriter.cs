namespace NatTypeTester.Domain.Configuration;

// 改配置的地方大多也要读当前值，所以带上读接口
public interface IAppConfigWriter : IAppConfigReader
{
	// update 由当前快照得出新的配置，经 AppConfig.Normalize 之后才换上；各次 update 逐个执行，update 抛出时配置不变
	ValueTask UpdateAsync(Func<AppConfig, AppConfig> update, CancellationToken cancellationToken = default);
}
