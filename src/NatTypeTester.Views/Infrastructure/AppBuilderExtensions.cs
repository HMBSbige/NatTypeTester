namespace NatTypeTester.Views.Infrastructure;

public static class AppBuilderExtensions
{
	public static AppBuilder UseNatTypeTesterApp(this AppBuilder builder)
	{
		return builder.UseReactiveUIWithMicrosoftDependencyResolver
		(
			static services =>
			{
				// ReactiveUI 经 Splat 的 LogHost 写日志，取不到 ILogManager 时会抛异常；这里注册 Splat 的默认实现，已有注册时不覆盖
				AppLocator.CurrentMutable.InitializeSplat();
				services.AddViews();
			},
			withResolver: static provider =>
			{
				ArgumentNullException.ThrowIfNull(provider);
				provider.GetRequiredService<NotificationExceptionHandler>().Install();
			},
			withReactiveUIBuilder: static rxBuilder => rxBuilder.WithExceptionHandler(NotificationExceptionHandler.ExceptionSignal)
		);
	}
}
