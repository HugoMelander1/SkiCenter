using PresentationsLager.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;

namespace PresentationsLager.Views;

public partial class AdministrationView : UserControl
{
    public AdministrationView()
    {
        InitializeComponent();
        Unloaded += (_, _) => { LosenordBox.Clear(); BekraftaLosenordBox.Clear(); };
    }

    private async void SkapaKonto_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not AdministrationViewModel viewModel) return;
        try
        {
            if (await viewModel.SkapaAnvandareAsync(LosenordBox.Password, BekraftaLosenordBox.Password))
            {
                LosenordBox.Clear();
                BekraftaLosenordBox.Clear();
            }
        }
        catch (Exception)
        {
            LosenordBox.Clear();
            BekraftaLosenordBox.Clear();
            MessageBox.Show("Kontot kunde inte skapas. Uppdatera listan och försök igen.",
                "Administration", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
