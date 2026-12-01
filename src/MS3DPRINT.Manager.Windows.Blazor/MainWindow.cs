using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.AspNetCore.Components.WebView.Wpf;
using Microsoft.Extensions.DependencyInjection;
using MS3DPRINT.Manager.Core.Storage;

namespace MS3DPRINT.Manager.Windows.Blazor;

/// <summary>Main window: only hosts the Blazor pages; everything visible is HTML/CSS from MS3DPRINT.Manager.Ui.</summary>
internal sealed class MainWindow : Window
{
    public MainWindow(IServiceProvider services)
    {
        Title = "MS3DPRINT Manager";
        Width = 1440;
        Height = 920;
        MinWidth = 960;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        // Same colour as the page background, so nothing flashes white while WebView2 starts.
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0B, 0x0D));

        var view = new BlazorWebView { HostPage = @"wwwroot\index.html", Services = services };
        view.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(Ui.App) });
        // WebView2 profile with the user's data, not next to the executable that Velopack replaces at each update.
        view.BlazorWebViewInitializing += (_, e) => e.UserDataFolder = Path.Combine(ApplicationPaths.DataDirectory, "WebView2");
        view.BlazorWebViewInitialized += (_, e) => e.WebView.DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x0B, 0x0B, 0x0D);
        Content = view;

        SourceInitialized += (_, _) => UseDarkTitleBar(new WindowInteropHelper(this).Handle);
    }

    public static IServiceProvider BuildServices()
    {
        var services = new ServiceCollection();
        services.AddWpfBlazorWebView();
#if DEBUG
        services.AddBlazorWebViewDeveloperTools();
#endif
        return services.BuildServiceProvider();
    }

    private static void UseDarkTitleBar(IntPtr window)
    {
        const int DwmwaUseImmersiveDarkMode = 20;
        var enabled = 1;
        _ = DwmSetWindowAttribute(window, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
