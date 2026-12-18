using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using HamrahSchool.API;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace HamrahSchool.Desktop.Services;

public sealed class DesktopApiHost : IAsyncDisposable
{
    private readonly WebApplication _application;

    public HttpClient HttpClient { get; }

    public string DatabasePath { get; }

    private DesktopApiHost(
        WebApplication application,
        HttpClient httpClient,
        string databasePath)
    {
        _application = application;
        HttpClient = httpClient;
        DatabasePath = databasePath;
    }

    public static async Task<DesktopApiHost> StartAsync(
        CancellationToken cancellationToken = default)
    {
        var localApplicationData =
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData);

        if (string.IsNullOrWhiteSpace(localApplicationData))
        {
            throw new InvalidOperationException(
                "مسیر اطلاعات محلی کاربر در سیستم پیدا نشد.");
        }

        var dataDirectory = Path.Combine(
            localApplicationData,
            "Hamrah Afghan Technology",
            "HAMRAH SCHOOL",
            "Data");

        Directory.CreateDirectory(dataDirectory);

        var databasePath = Path.Combine(
            dataDirectory,
            "hamrah-school.db");

        var application = await ApiApplication.BuildAsync(
            Array.Empty<string>(),
            configureBuilder: builder =>
            {
                builder.Environment.EnvironmentName =
                    Environments.Production;

                builder.Configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:SchoolDatabase"] =
                            $"Data Source={databasePath}"
                    });

                builder.WebHost.ConfigureKestrel(
                    options =>
                    {
                        options.Listen(
                            IPAddress.Loopback,
                            0);
                    });
            },
            applyMigrations: true,
            enableHttpsRedirection: false);

        try
        {
            await application.StartAsync(cancellationToken);

            var server = application.Services
                .GetRequiredService<IServer>();

            var addressesFeature = server.Features
                .Get<IServerAddressesFeature>();

            var address = addressesFeature?.Addresses
                .FirstOrDefault(
                    value => value.StartsWith(
                        "http://127.0.0.1:",
                        StringComparison.OrdinalIgnoreCase));

            if (string.IsNullOrWhiteSpace(address))
            {
                throw new InvalidOperationException(
                    "آدرس محلی API دریافت نشد.");
            }

            var httpClient = new HttpClient
            {
                BaseAddress = new Uri(address),
                Timeout = TimeSpan.FromSeconds(30)
            };

            return new DesktopApiHost(
                application,
                httpClient,
                databasePath);
        }
        catch
        {
            await application.StopAsync();
            await application.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        HttpClient.Dispose();

        await _application.StopAsync();

        await _application.DisposeAsync();
    }
}
