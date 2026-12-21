namespace NatTypeTester.Application.Tests;

// 只看得到实际用到的程序集，项目引用了但没有用到的库不算
public sealed class LayeringTest
{
	private static readonly string[] Libraries = ["STUN", "STUN.Protocol", "Socks5", "Tls", "CryptoBase", "CryptoBase.X509"];

	// STUN 协议库和它用到的代理、加密库只由基础设施层使用，换掉时内层不受影响
	[Test]
	[Arguments(typeof(NatType), DisplayName = "Domain.Shared")]
	[Arguments(typeof(AppConfig), DisplayName = "Domain")]
	[Arguments(typeof(IRfc5780AppService), DisplayName = "Application.Contracts")]
	[Arguments(typeof(ApplicationServiceCollectionExtensions), DisplayName = "Application")]
	[Arguments(typeof(ViewModelBase), DisplayName = "ViewModels")]
	public async Task InnerLayersDoNotReferenceTheLibrariesAsync(Type type)
	{
		await Assert.That(References(type).Intersect(Libraries)).IsEmpty();
	}

	// 基础设施层只实现领域层的端口，不依赖用例和契约
	[Test]
	public async Task InfrastructureDoesNotReferenceTheApplicationAsync()
	{
		await Assert.That(References(typeof(InfrastructureServiceCollectionExtensions))).DoesNotContain(typeof(ApplicationServiceCollectionExtensions).Assembly.GetName().Name).And.DoesNotContain(typeof(IRfc5780AppService).Assembly.GetName().Name);
	}

	private static string?[] References(Type type)
	{
		return [.. type.Assembly.GetReferencedAssemblies().Select(static name => name.Name)];
	}
}
