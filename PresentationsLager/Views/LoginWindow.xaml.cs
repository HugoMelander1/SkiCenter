using PresentationsLager.ViewModels;
using System;
using System.ComponentModel;
using System.Windows;

namespace PresentationsLager.Views;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;
    private readonly Microsoft.EntityFrameworkCore.IDbContextFactory<DataLager.SkiCenterDbContext> _contextFactory;

    // Konstruktor som tar emot en instans av LoginViewModel
    public LoginWindow(
        LoginViewModel viewModel,
        Microsoft.EntityFrameworkCore.IDbContextFactory<DataLager.SkiCenterDbContext> contextFactory)
    {
        InitializeComponent();

        _viewModel = viewModel;
        _contextFactory = contextFactory;
        DataContext = viewModel;

        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        _viewModel.InloggningLyckades += ViewModel_InloggningLyckades;
    }


    // Hanterar händelsen när inloggningen lyckas
    private void ViewModel_InloggningLyckades(
        AffarsLager.InloggadAnvandare anvandare)
    {
        // öppna huvudfönstret och stäng inloggningsfönstret
        var mainWindow = new MainWindow(_contextFactory, anvandare);

        Application.Current.MainWindow = mainWindow;
        mainWindow.Show();
        Close();
    }

    private void LosenordBox_PasswordChanged(
        object sender,
        RoutedEventArgs e)
    {
        if (DataContext is LoginViewModel viewModel)
        {
            viewModel.Losenord = LosenordBox.Password;
        }
    }

    private void ViewModel_PropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LoginViewModel.Losenord) &&
            string.IsNullOrEmpty(_viewModel.Losenord))
        {
            LosenordBox.Clear();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        _viewModel.InloggningLyckades -= ViewModel_InloggningLyckades;
        LosenordBox.Clear();
        _viewModel.Losenord = string.Empty;

        base.OnClosed(e);
    }
}
