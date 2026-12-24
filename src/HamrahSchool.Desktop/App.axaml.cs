using System;
using System.Net.Http;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using HamrahSchool.Desktop.ViewModels;
using HamrahSchool.Desktop.Views;

namespace HamrahSchool.Desktop;

public partial class App : Application
{
    private readonly HttpClient? _httpClient;

    public App()
    {
    }

    public App(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (_httpClient is null)
                throw new InvalidOperationException("Desktop HttpClient was not provided.");

            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainViewModel(_httpClient),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
