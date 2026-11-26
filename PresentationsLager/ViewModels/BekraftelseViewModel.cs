using AffarsLager;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed class BekraftelseViewModel : ObservableObject
{
    private readonly EmailService _emailService;
    private readonly InloggadAnvandare? _inloggadAnvandare;

    public bool KanHanteraBekraftelser =>
        _inloggadAnvandare != null &&
        _inloggadAnvandare.AnvandareID > 0 &&
        BehorighetsRegler.HarBehorighet(
            _inloggadAnvandare.Roll,
            Behorighet.HanteraBekraftelser);

    public bool KanLaddaBekraftelser =>
        KanHanteraBekraftelser && !Laddar;

    public BekraftelseViewModel(
        EmailService emailService,
        InloggadAnvandare? anvandare = null)
    {
        _emailService = emailService;
        _inloggadAnvandare = anvandare;
        Bekraftelser = new ObservableCollection<BekraftelseDTO>();

        LaddaBekraftelserCommand = new AsyncRelayCommand(
            LaddaBekraftelserAsync,
            () => KanLaddaBekraftelser);

        if (KanHanteraBekraftelser)
        {
            _ = LaddaBekraftelserAsync();
        }
    }

    private BekraftelseDTO? _valdBekraftelse;

    public BekraftelseDTO? ValdBekraftelse
    {
        get => _valdBekraftelse;
        set => SetProperty(ref _valdBekraftelse, value);
    }

    private string _statusMeddelande = string.Empty;

    public string StatusMeddelande
    {
        get => _statusMeddelande;
        set => SetProperty(ref _statusMeddelande, value);
    }

    private bool _laddar;

    public bool Laddar
    {
        get => _laddar;
        private set
        {
            if (SetProperty(ref _laddar, value))
            {
                OnPropertyChanged(nameof(KanLaddaBekraftelser));
                LaddaBekraftelserCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public ObservableCollection<BekraftelseDTO> Bekraftelser { get; }

    public IAsyncRelayCommand LaddaBekraftelserCommand { get; }

    public async Task LaddaBekraftelserAsync()
    {
        if (!KanHanteraBekraftelser)
        {
            ValdBekraftelse = null;
            Bekraftelser.Clear();
            StatusMeddelande = "Du saknar behörighet att hantera bekräftelser.";
            return;
        }

        if (Laddar) return;

        Laddar = true;

        try
        {
            StatusMeddelande = "Hämtar bekräftelser...";
            var lista = await _emailService.HämtaAllaBekraftelserAsync();

            ValdBekraftelse = null;
            Bekraftelser.Clear();

            foreach (var bekraftelse in lista)
            {
                Bekraftelser.Add(bekraftelse);
            }

            StatusMeddelande =
                $"Antal inlästa bekräftelser: {Bekraftelser.Count}";
        }
        catch (Exception ex)
        {
            ValdBekraftelse = null;
            Bekraftelser.Clear();
            StatusMeddelande = $"Fel vid hämtning: {ex.Message}";
        }
        finally
        {
            Laddar = false;
        }
    }
}
