using System.Windows;
using Leaf.Services;
using Leaf.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wpf.Ui;
using Wpf.Ui.DependencyInjection;

namespace Leaf;

public partial class App : Application
{
    private static readonly IHost _host = Host
        .CreateDefaultBuilder()
        .ConfigureServices((_, services) =>
        {
            services.AddNavigationViewPageProvider();
            services.AddSingleton<INavigationService, NavigationService>();

            // Core services
            services.AddSingleton<IDevice, SimulatorDevice>();
            services.AddSingleton<CaptureStore>(_ => CaptureStore.Instance);

            // Pages
            services.AddSingleton<MeasurePage>();
            services.AddSingleton<InspectPage>();
            services.AddSingleton<AnalysePage>();
            services.AddSingleton<HistoryPage>();
            services.AddSingleton<SettingsPage>();

            // Shell
            services.AddSingleton<MainWindow>();
        })
        .Build();

    public static T Get<T>() where T : class
        => _host.Services.GetRequiredService<T>();

    protected override async void OnStartup(StartupEventArgs e)
    {
        await _host.StartAsync();
        SettingsStore.Load();
        CaptureStore.Instance.LoadFromDisk();
        Get<MainWindow>().Show();
        base.OnStartup(e);
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        SettingsStore.Save(App.Settings);
        await _host.StopAsync();
        _host.Dispose();
        base.OnExit(e);
    }

    public static AppSettings Settings { get; private set; } = new();
}