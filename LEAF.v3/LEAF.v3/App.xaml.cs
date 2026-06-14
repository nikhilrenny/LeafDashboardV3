using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
        RegisterScrollWheelFix();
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

    // ── Smooth scroll-wheel fix ───────────────────────────────
    // Accumulates the target offset across rapid wheel events so
    // each notch extends the animation rather than restarting it.

    private static readonly Dictionary<ScrollViewer, double> _scrollTargets = [];

    private static void RegisterScrollWheelFix()
    {
        EventManager.RegisterClassHandler(
            typeof(UIElement),
            UIElement.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(OnPreviewMouseWheel));
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled) return;

        var sv = FindScrollableAncestor(e.OriginalSource as DependencyObject);
        if (sv is null) return;

        e.Handled = true;

        // If already animating use the in-flight target, otherwise current offset
        if (!_scrollTargets.TryGetValue(sv, out var target))
            target = sv.VerticalOffset;

        target = Math.Clamp(target - e.Delta, 0, sv.ScrollableHeight);
        _scrollTargets[sv] = target;

        var anim = new DoubleAnimation
        {
            To             = target,
            Duration       = TimeSpan.FromMilliseconds(400),
            EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut },
        };
        anim.Completed += (_, _) => _scrollTargets.Remove(sv);

        sv.BeginAnimation(ScrollViewerBehavior.VerticalOffsetProperty, anim);
    }

    private static ScrollViewer? FindScrollableAncestor(DependencyObject? obj)
    {
        while (obj is not null)
        {
            if (obj is ScrollViewer sv && sv.ScrollableHeight > 0)
                return sv;
            obj = VisualTreeHelper.GetParent(obj);
        }
        return null;
    }
}

// ── Attached property to animate ScrollViewer.VerticalOffset ──

public static class ScrollViewerBehavior
{
    public static readonly DependencyProperty VerticalOffsetProperty =
        DependencyProperty.RegisterAttached(
            "VerticalOffset",
            typeof(double),
            typeof(ScrollViewerBehavior),
            new PropertyMetadata(0.0, OnVerticalOffsetChanged));

    public static void SetVerticalOffset(DependencyObject obj, double value)
        => obj.SetValue(VerticalOffsetProperty, value);

    public static double GetVerticalOffset(DependencyObject obj)
        => (double)obj.GetValue(VerticalOffsetProperty);

    private static void OnVerticalOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ScrollViewer sv)
            sv.ScrollToVerticalOffset((double)e.NewValue);
    }
}
