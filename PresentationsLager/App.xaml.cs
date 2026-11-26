using AffarsLager;
using DataLager;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PresentationsLager.ViewModels;
using PresentationsLager.Views;
using System;
using System.Windows;

namespace PresentationsLager;

public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _host = Host.CreateDefaultBuilder()
                .ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddUserSecrets<App>();
                })
                .ConfigureServices((context, services) =>
                {
                    string connectionString =
                        context.Configuration.GetConnectionString("SkiCenter")
                        ?? throw new InvalidOperationException(
                            "Ingen lokal anslutningssträng hittades. Lägg till ConnectionStrings:SkiCenter i portföljversionens User Secrets.");

                    services.AddDbContextFactory<SkiCenterDbContext>(options =>
                        options.UseSqlServer(connectionString));

                    services.AddSingleton<InloggningsService>();
                    services.AddSingleton<LoginViewModel>();
                    services.AddSingleton<LoginWindow>();
                    services.AddSingleton<MainWindow>();
                })
                .Build();

            await _host.StartAsync();

            var contextFactory =
                _host.Services.GetRequiredService<
                    IDbContextFactory<SkiCenterDbContext>>();

            await using SkiCenterDbContext dbContext =
                await contextFactory.CreateDbContextAsync();

            if (!await dbContext.Database.CanConnectAsync())
            {
                throw new InvalidOperationException(
                    "Databasen kunde inte nås.");
            }


            int antalArtiklar =
                await dbContext.Artikels.CountAsync();

            MessageBox.Show(
                "Databasanslutningen fungerar.\n\n" +
                $"{antalArtiklar} artiklar hittades.",
                "SkiCenter",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            LoginWindow loginWindow =
                _host.Services.GetRequiredService<LoginWindow>();

            MainWindow = loginWindow;
            loginWindow.Show();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Ett fel uppstod vid uppstart.\n\n{exception.Message}",
                "SkiCenter",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(-1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }

        base.OnExit(e);
    }
}
