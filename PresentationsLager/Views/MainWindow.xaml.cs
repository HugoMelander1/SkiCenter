using AffarsLager;
using DataLager;
using Microsoft.EntityFrameworkCore;
using PresentationsLager.ViewModels;
using System;
using System.Windows;

namespace PresentationsLager.Views;

public partial class MainWindow : Window
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;

    public MainWindow(
        IDbContextFactory<SkiCenterDbContext> contextFactory,
        InloggadAnvandare? anvandare = null)
    {
        InitializeComponent();

        _contextFactory = contextFactory;


        // Statistik
        var statistikService = new StatistikService(contextFactory, anvandare);
        var statistikViewModel = new StatistikViewModel(statistikService, anvandare);

        // E-post och bekräftelser
        var emailService = new EmailService(contextFactory, anvandare);
        var bekraftelseViewModel = new BekraftelseViewModel(emailService, anvandare);

        // Kundhantering
        var kundService = new KundService(contextFactory, anvandare);

        var kundViewModel =
            new KundViewModel(kundService, anvandare);

        // Gemensam hantering av bokningens innehåll
        var bokningsinnehallService =
            new BokningsinnehallService(contextFactory, anvandare);

        // Boendebokning och bokningsöversikt
        var bokningsService =
            new BokningsService(contextFactory, emailService, anvandare);

        var bokningViewModel = new BokningViewModel(
            bokningsService,
            bokningsinnehallService,
            emailService,
            anvandare);

        // PB-038: Betalningshantering
        var betalningsRepository =
            new BetalningsRepository(contextFactory);

        var betalningsService =
            new BetalningsService(betalningsRepository, contextFactory, anvandare);

        var betalningsViewModel = new BetalningsViewModel(
            betalningsService,
            anvandare);

        bokningViewModel.AnslutBetalningar(
            betalningsViewModel);

        // Utrustning
        var utrustningsRepository =
            new UtrustningsRepository(contextFactory);

        var utrustningsService =
            new UtrustningsService(utrustningsRepository, contextFactory, anvandare);

        var utrustningViewModel = new UtrustningViewModel(
             utrustningsService,
             bokningsinnehallService,
             anvandare);

        // Privatlektioner
        var privatlektionsService =
            new PrivatlektionsService(contextFactory, anvandare);

        var privatlektionViewModel = new PrivatlektionViewModel(
            privatlektionsService,
            bokningsinnehallService,
            anvandare);

        // Skidskola
        var skidskoleService =
            new SkidskoleService(contextFactory, anvandare);

        var skidskoleViewModel = new SkidskoleViewModel(
            skidskoleService,
            bokningsinnehallService,
            anvandare,
            privatlektionViewModel);

        // Faktureringsunderlag
        var faktureringViewModel =
            new FaktureringViewModel(bokningsinnehallService, anvandare);

        var administrationsService = new AdministrationsService(contextFactory, anvandare);
        var administrationViewModel = new AdministrationViewModel(administrationsService, anvandare);

        // Gemensam navigation
        DataContext = new MainWindowViewModel(
            kundViewModel,
            bokningViewModel,
            utrustningViewModel,
            skidskoleViewModel,
            faktureringViewModel,
            bekraftelseViewModel,
            statistikViewModel,
            anvandare,
            administrationViewModel);

        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= MainWindow_Loaded;

        if (DataContext is not MainWindowViewModel viewModel)
            return;

        try
        {
            await viewModel.InitialiseraStartvyAsync();
        }
        catch (Exception)
        {
            MessageBox.Show(
                "Startvyn kunde inte laddas. Försök uppdatera via menyn.",
                "SkiCenter",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void LoggaUt_Click(
        object sender,
        RoutedEventArgs e)
    {
        var inloggningsService =
            new InloggningsService(_contextFactory);

        var loginViewModel =
            new LoginViewModel(inloggningsService);

        var loginWindow =
            new LoginWindow(loginViewModel, _contextFactory);

        Application.Current.MainWindow = loginWindow;

        loginWindow.Show();
        Close();
    }

}
