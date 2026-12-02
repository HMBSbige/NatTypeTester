namespace NatTypeTester.ViewModels;

public static class ViewModelsServiceCollectionExtensions
{
	public static IServiceCollection AddViewModels(this IServiceCollection services)
	{
		services.TryAddSingleton(TimeProvider.System);

		services.TryAddSingleton<ApplicationSettingsViewModel>();
		services.TryAddSingleton<ConnectionSettingsViewModel>();
		services.TryAddSingleton<StunServerSettingsViewModel>();
		services.TryAddSingleton<UpdateSettingsViewModel>();
		services.TryAddSingleton<MainWindowViewModel>();
		services.TryAddSingleton<RFC3489ViewModel>();
		services.TryAddSingleton<RFC5780ViewModel>();
		services.TryAddSingleton<SettingsViewModel>();

		return services;
	}
}
