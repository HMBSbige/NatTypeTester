using NatTypeTester.Application;
using NatTypeTester.Infrastructure;

namespace NatTypeTester.Views;

public static class ViewsServiceCollectionExtensions
{
	public static IServiceCollection AddViews(this IServiceCollection services)
	{
		services.AddInfrastructure();
		services.AddApplication();
		services.AddViewModels();

		services.TryAddSingleton<INotificationService, NotificationService>();
		services.TryAddSingleton<IClipboardService, ClipboardService>();
		services.TryAddSingleton<ILauncherService, LauncherService>();
		services.TryAddSingleton<ILanguageService, LanguageService>();
		services.TryAddSingleton<NotificationExceptionHandler>();
		services.TryAddSingleton<ApplicationShell>();

		return services;
	}
}
