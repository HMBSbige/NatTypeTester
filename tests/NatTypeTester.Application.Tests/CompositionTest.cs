namespace NatTypeTester.Application.Tests;

// 组合根按同样的顺序注册三层，界面层只补平台服务；任何一层少注册了依赖，启动时才会在解析时失败
public sealed class CompositionTest
{
	[Test]
	public async Task EveryRegisteredServiceCanBeConstructedAsync()
	{
		await Assert.That(() =>
		{
			using ServiceProvider provider = CreateServices().BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
		}).ThrowsNothing();
	}

	// 只检查构造关系，不解析服务，测试里不会建出任何 Avalonia 对象
	[Test]
	public async Task EveryServiceRegisteredByTheViewsCanBeConstructedAsync()
	{
		ServiceCollection services = new();
		services.AddViews();

		await Assert.That(() =>
		{
			using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
		}).ThrowsNothing();
	}

	// 分成两份时，读的一方看不到写入的修改
	[Test]
	public async Task ConfigIsReadAndWrittenThroughOneInstanceAsync()
	{
		await using ServiceProvider provider = CreateServices().BuildServiceProvider();

		await Assert.That(provider.GetRequiredService<IAppConfigReader>()).IsSameReferenceAs(provider.GetRequiredService<IAppConfigWriter>());
	}

	private static ServiceCollection CreateServices()
	{
		ServiceCollection services = new();
		services.AddInfrastructure();
		services.AddApplication();
		services.AddViewModels();

		services.AddSingleton<ILauncherService>(ILauncherService.Mock());
		services.AddSingleton<IClipboardService>(IClipboardService.Mock());
		services.AddSingleton<INotificationService>(INotificationService.Mock());
		services.AddSingleton<ILanguageService>(ILanguageService.Mock());

		return services;
	}
}
