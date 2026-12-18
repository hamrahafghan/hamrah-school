using System;
using System.Threading.Tasks;
using Avalonia;
using HamrahSchool.Desktop.Services;

namespace HamrahSchool.Desktop;

sealed class Program
{
    [STAThread]
    public static async Task Main(string[] args)
    {
        DesktopApiHost? apiHost = null;

        try
        {
            // راه‌اندازی API پیش از نمایش پنجره
            apiHost = await DesktopApiHost.StartAsync();

            Console.WriteLine("HAMRAH SCHOOL API started.");
            Console.WriteLine(
                $"Database: {apiHost.DatabasePath}");
            Console.WriteLine(
                $"API Address: {apiHost.HttpClient.BaseAddress}");

            BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                "HAMRAH SCHOOL startup failed:");

            Console.Error.WriteLine(exception);
            throw;
        }
        finally
        {
            // توقف API پس از خروج از برنامه دسکتاپ
            if (apiHost is not null)
            {
                await apiHost.DisposeAsync();

                Console.WriteLine(
                    "HAMRAH SCHOOL API stopped.");
            }
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
