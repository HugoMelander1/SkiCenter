using AffarsLager;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.ComponentModel;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly KundViewModel _kundViewModel;
    private readonly BokningViewModel _bokningViewModel;
    private readonly UtrustningViewModel _utrustningViewModel;
    private readonly SkidskoleViewModel _skidskoleViewModel;
    private readonly FaktureringViewModel _faktureringViewModel;
    private readonly BekraftelseViewModel _bekraftelseViewModel;
    private readonly StatistikViewModel _statistikViewModel;
    private readonly AdministrationViewModel? _administrationViewModel;


    private object _aktuellVy;
    private bool _visaBoendeformular;
    private bool _ombokningPagar;
    private bool _startvyInitierad;

    public string InloggadText
    {
        get
        {
            if (_inloggadAnvandare == null)
                return "Ingen användare inloggad";

            string namn = string.IsNullOrWhiteSpace(_inloggadAnvandare.Namn)
                ? _inloggadAnvandare.Anvandarnamn
                : _inloggadAnvandare.Namn;

            return $"Inloggad: {namn} ({_inloggadAnvandare.Roll})";
        }
    }

    public async Task InitialiseraStartvyAsync()
    {
        if (_startvyInitierad || _inloggadAnvandare == null ||
            _inloggadAnvandare.AnvandareID <= 0)
        {
            return;
        }

        _startvyInitierad = true;

        switch (_inloggadAnvandare.Roll)
        {
            case "Master":
            case "Reception":
                // Betalstatus beräknas efter att bokningslistan har hämtats.
                await _bokningViewModel.InitialLaddning;
                await _bokningViewModel.LaddaBetalningarAsync();
                break;

            case "Skidshop":
                await _utrustningViewModel.LaddaAsync();
                break;

            case "Ekonomi":
                await _faktureringViewModel.LaddaAsync();
                break;

            case "Administratör":
                if (_administrationViewModel != null)
                    await _administrationViewModel.UppdateraAsync();
                break;

                // Statistikvyn startar redan sin tillåtna laddning i konstruktorn.
        }
    }


    public object AktuellVy
    {
        get => _aktuellVy;
        private set
        {
            SetProperty(ref _aktuellVy, value);
            UppdateraMeny();
        }
    }

    public bool VisarKunder => ReferenceEquals(AktuellVy, _kundViewModel);
    public bool VisarBokningar =>
        ReferenceEquals(AktuellVy, _bokningViewModel) && !_visaBoendeformular;
    public bool VisarBokaBoende =>
        ReferenceEquals(AktuellVy, _bokningViewModel) && _visaBoendeformular;
    public bool VisarUtrustning => ReferenceEquals(AktuellVy, _utrustningViewModel);
    public bool VisarSkidskola => ReferenceEquals(AktuellVy, _skidskoleViewModel);
    public bool VisarFakturering => ReferenceEquals(AktuellVy, _faktureringViewModel);
    public bool VisarBekraftelser => ReferenceEquals(AktuellVy, _bekraftelseViewModel);
    public bool VisarStatistik => ReferenceEquals(AktuellVy, _statistikViewModel);
    public bool VisarAdministration => _administrationViewModel != null &&
        ReferenceEquals(AktuellVy, _administrationViewModel);
    public bool KanVisaAdministration => _administrationViewModel != null &&
        HarBehorighet(Behorighet.HanteraGrunddata);



    public IRelayCommand VisaKunderCommand { get; }
    public IAsyncRelayCommand VisaBokningarCommand { get; }
    public IRelayCommand VisaBokaBoendeCommand { get; }
    public IAsyncRelayCommand VisaUtrustningCommand { get; }
    public IRelayCommand VisaSkidskolaCommand { get; }
    public IAsyncRelayCommand VisaFaktureringCommand { get; }
    public IAsyncRelayCommand VisaBekraftelserCommand { get; }
    public IAsyncRelayCommand VisaStatistikCommand { get; }
    public IAsyncRelayCommand VisaAdministrationCommand { get; }

    // Den inloggade användaren styr navigation och startvy.
    public MainWindowViewModel(
        KundViewModel kundViewModel,
        BokningViewModel bokningViewModel,
        UtrustningViewModel utrustningViewModel,
        SkidskoleViewModel skidskoleViewModel,
        FaktureringViewModel faktureringViewModel,
        BekraftelseViewModel bekraftelseViewModel,
        StatistikViewModel statistikViewModel,
        InloggadAnvandare? anvandare = null,
        AdministrationViewModel? administrationViewModel = null)
    {
        _inloggadAnvandare = anvandare;
        _kundViewModel = kundViewModel;
        _bokningViewModel = bokningViewModel;
        _utrustningViewModel = utrustningViewModel;
        _skidskoleViewModel = skidskoleViewModel;
        _faktureringViewModel = faktureringViewModel;
        _bekraftelseViewModel = bekraftelseViewModel;
        _statistikViewModel = statistikViewModel;
        _administrationViewModel = administrationViewModel;
        _aktuellVy = anvandare?.Roll switch
        {
            "Master" or "Reception" => _bokningViewModel,
            "Skidshop" => _utrustningViewModel,
            "Ekonomi" => _faktureringViewModel,
            "Marknadschef" => _statistikViewModel,
            "Administratör" => (object?)_administrationViewModel ?? "Administration är inte ansluten.",
            _ => "Ingen behörig startvy finns för kontot."
        };

        _bokningViewModel.OppnaUtrustningspostAsync = OppnaUtrustningspostAsync;
        _bokningViewModel.OppnaSkidskolepostAsync = OppnaSkidskolepostAsync;
        _bokningViewModel.PropertyChanged += Bokning_PropertyChanged;

        VisaKunderCommand = new RelayCommand(() => AktuellVy = _kundViewModel, () => KanVisaKunder);
        VisaBokningarCommand = new AsyncRelayCommand(VisaBokningarAsync, () => KanVisaBokningar);
        VisaBokaBoendeCommand = new RelayCommand(VisaBoendeformular, () => KanVisaBokaBoende);
        VisaUtrustningCommand = new AsyncRelayCommand(VisaUtrustningAsync, () => KanVisaUtrustning);
        VisaSkidskolaCommand = new RelayCommand(() => AktuellVy = _skidskoleViewModel, () => KanVisaSkidskola);
        VisaFaktureringCommand = new AsyncRelayCommand(VisaFaktureringAsync, () => KanVisaFakturering);
        VisaBekraftelserCommand = new AsyncRelayCommand(VisaBekraftelserAsync, () => KanVisaBekraftelser);
        VisaStatistikCommand = new AsyncRelayCommand(VisaStatistikAsync, () => KanVisaStatistik);
        VisaAdministrationCommand = new AsyncRelayCommand(VisaAdministrationAsync, () => KanVisaAdministration);

    }

    private void UppdateraMeny()
    {
        OnPropertyChanged(nameof(VisarKunder));
        OnPropertyChanged(nameof(VisarBokningar));
        OnPropertyChanged(nameof(VisarBokaBoende));
        OnPropertyChanged(nameof(VisarUtrustning));
        OnPropertyChanged(nameof(VisarSkidskola));
        OnPropertyChanged(nameof(VisarFakturering));
        OnPropertyChanged(nameof(VisarBekraftelser));
        OnPropertyChanged(nameof(VisarStatistik));
        OnPropertyChanged(nameof(VisarAdministration));
    }


    private async Task VisaAdministrationAsync()
    {
        if (!KanVisaAdministration) return;
        AktuellVy = _administrationViewModel!;
        await _administrationViewModel!.UppdateraAsync();
    }

    private async Task VisaStatistikAsync()
    {
        if (!KanVisaStatistik) return;
        AktuellVy = _statistikViewModel;
        await _statistikViewModel.HämtaStatistikAsync();
    }

    private void VisaBoendeformular()
    {
        if (!KanVisaBokaBoende) return;
        _visaBoendeformular = true;
        AktuellVy = _bokningViewModel;
    }

    private async Task VisaBokningarAsync()
    {
        if (!KanVisaBokningar) return;
        _visaBoendeformular = false;
        AktuellVy = _bokningViewModel;

        await _bokningViewModel.UppdateraOversiktAsync();
        await _bokningViewModel.LaddaBetalningarAsync();
    }

    // Den befintliga ombokningsmetoden talar redan om när redigeringsläget ändras.
    private void Bokning_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BokningViewModel.ÄrIRedigeringsLäge))
            return;

        if (_bokningViewModel.ÄrIRedigeringsLäge)
        {
            _ombokningPagar = true;
            VisaBoendeformular();
        }
        else if (_ombokningPagar)
        {
            _ombokningPagar = false;
            _visaBoendeformular = false;
            AktuellVy = _bokningViewModel;
        }
    }

    private async Task VisaUtrustningAsync()
    {
        if (!KanVisaUtrustning) return;
        if (VisarUtrustning) return;
        AktuellVy = _utrustningViewModel;
        await _utrustningViewModel.LaddaAsync();
    }

    private async Task VisaFaktureringAsync()
    {
        if (!KanVisaFakturering) return;
        AktuellVy = _faktureringViewModel;
        await _faktureringViewModel.LaddaAsync();
    }

    private async Task VisaBekraftelserAsync()
    {
        if (!KanVisaBekraftelser) return;
        AktuellVy = _bekraftelseViewModel;
        await _bekraftelseViewModel.LaddaBekraftelserAsync();
    }

    private async Task OppnaUtrustningspostAsync(int bokningId, int bokningsradId)
    {
        if (!KanVisaUtrustning) throw new UnauthorizedAccessException("Du saknar behörighet till utrustning.");
        await _utrustningViewModel.OppnaForAndringAsync(bokningId, bokningsradId);
        AktuellVy = _utrustningViewModel;
    }

    private async Task OppnaSkidskolepostAsync(int bokningId, int bokningsradId)
    {
        if (!KanVisaSkidskola) throw new UnauthorizedAccessException("Du saknar behörighet till skidskola.");
        var post = _bokningViewModel.ValdBokningspost;
        if (post == null || post.BokningsradID != bokningsradId ||
            _bokningViewModel.ValdBokningIÖversikt?.BokningID != bokningId)
            throw new InvalidOperationException("Markera skidskoleposten igen.");

        switch (post.Skidskoletyp)
        {
            case "GRUPP":
                await _skidskoleViewModel.OppnaForOmbokningAsync(bokningId, bokningsradId);
                _skidskoleViewModel.ValdSkidskoleFlik = 0;
                break;
            case "PRIVAT":
                var privatlektion = _skidskoleViewModel.Privatlektion
                    ?? throw new InvalidOperationException("Privatlektionsvyn är inte ansluten.");
                await privatlektion.OppnaForAndringAsync(bokningId, bokningsradId);
                _skidskoleViewModel.ValdSkidskoleFlik = 1;
                break;
            default:
                throw new InvalidOperationException(
                    "Postens lektionstyp kunde inte identifieras. Uppdatera bokningens poster.");
        }
        AktuellVy = _skidskoleViewModel;
    }
}
