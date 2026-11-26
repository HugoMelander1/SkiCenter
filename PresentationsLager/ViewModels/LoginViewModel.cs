using AffarsLager;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed class LoginViewModel : ObservableObject
{
    private readonly InloggningsService _inloggningsService;

    private string _anvandarnamn = string.Empty;
    private string _losenord = string.Empty;
    private string _felmeddelande = string.Empty;

    public string Anvandarnamn
    {
        get => _anvandarnamn;
        set => SetProperty(ref _anvandarnamn, value);
    }

    public string Losenord
    {
        get => _losenord;
        set => SetProperty(ref _losenord, value);
    }

    public string Felmeddelande
    {
        get => _felmeddelande;
        private set
        {
            if (SetProperty(ref _felmeddelande, value))
            {
                OnPropertyChanged(nameof(IsErrorVisible));
            }
        }
    }

    public bool IsErrorVisible => !string.IsNullOrEmpty(Felmeddelande);

    public IAsyncRelayCommand LoggaInCommand { get; }

    public event Action<InloggadAnvandare>? InloggningLyckades;

    public LoginViewModel(InloggningsService inloggningsService)
    {
        _inloggningsService = inloggningsService;
        LoggaInCommand = new AsyncRelayCommand(LoggaInAsync);
    }

    private async Task LoggaInAsync()
    {
        Felmeddelande = string.Empty;

        if (string.IsNullOrWhiteSpace(Anvandarnamn) ||
            string.IsNullOrWhiteSpace(Losenord))
        {
            Felmeddelande = "Fyll i användarnamn och lösenord.";
            return;
        }

        InloggadAnvandare? anvandare;

        try
        {
            anvandare = await _inloggningsService.LoggaInAsync(
                Anvandarnamn,
                Losenord);
        }
        catch (Exception)
        {
            Felmeddelande =
                "Det gick inte att logga in just nu. " +
                "Kontrollera anslutningen och försök igen.";
            return;
        }
        finally
        {
            Losenord = string.Empty;
        }

        if (anvandare is null)
        {
            Felmeddelande =
                "Inloggningen nekades. Kontrollera dina uppgifter " +
                "och att kontot är aktivt.";
            return;
        }

        bool kandRoll = anvandare.Roll is
            "Master" or
            "Administratör" or
            "Reception" or
            "Skidshop" or
            "Ekonomi" or
            "Marknadschef";

        if (anvandare.AnvandareID <= 0 || !kandRoll)
        {
            Felmeddelande =
                "Kontot saknar en giltig roll för personalportalen.";
            return;
        }

        InloggningLyckades?.Invoke(anvandare);
    }
}