using AffarsLager;
using AffärsLager.DTO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;

using System.Linq;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed class KundViewModel : ObservableObject
{
    private readonly KundService _kundService;

    // PB-007: Användaren som ska kontrolleras vid uppdatering av kunduppgifter.
    private readonly InloggadAnvandare? _inloggadAnvandare;

    // PB-006: Kunden som har öppnats i formuläret.
    private KundDTO? _oppnadKund;

    // PB-008: Hindrar äldre historiksvar från att visas för en annan kund.
    private int _historikLaddningId;

    public bool RedigerarKund => _oppnadKund != null;

    public bool NyKund => !RedigerarKund;

    public bool KanHanteraKunder =>
    _inloggadAnvandare != null &&
    BehorighetsRegler.HarBehorighet(
        _inloggadAnvandare.Roll,
        Behorighet.HanteraKunder);

    public bool KanLasaKunder =>
        _inloggadAnvandare != null &&
        _inloggadAnvandare.AnvandareID > 0 &&
        BehorighetsRegler.HarBehorighet(
            _inloggadAnvandare.Roll, Behorighet.LasaKunder);

    public bool KanUppdateraKund => KanHanteraKunder;

    public bool KanVisaKundformular =>
        KanHanteraKunder || (KanLasaKunder && RedigerarKund);

    public bool KunduppgifterSkrivskyddade => !KanHanteraKunder;


    public bool KanAngeForetagsvillkor => NyKund &&
        _inloggadAnvandare != null &&
        BehorighetsRegler.HarBehorighet(
            _inloggadAnvandare.Roll, Behorighet.HanteraForetagsvillkor);

    public string FormularRubrik => _oppnadKund == null
        ? (KanHanteraKunder ? "Registrera kund" : "Kunder")
        : $"Kund {_oppnadKund.Kundnummer}";

    public string SparaKnappText => RedigerarKund
        ? "Spara ändringar"
        : "Spara kund";

    public string HistorikRubrik => _oppnadKund == null
        ? "Kundhistorik"
        : $"Historik för kund {_oppnadKund.Kundnummer}";


    // Konstruktor som tar emot en instans av KundService
    public KundViewModel(
        KundService kundService,
        InloggadAnvandare? anvandare = null)
    {
        _kundService = kundService;
        _inloggadAnvandare = anvandare;

        Kunder = new ObservableCollection<KundDTO>();

        SparaKundCommand = new AsyncRelayCommand(
             SparaKundAsync,
             () => KanHanteraKunder);

        OppnaKundCommand = new AsyncRelayCommand(
            OppnaKundAsync,
            () => KanLasaKunder && HarValtKund);

        UppdateraHistorikCommand = new AsyncRelayCommand(
            LaddaHistorikAsync,
            () => KanLasaKunder && RedigerarKund);

        SökCommand = new AsyncRelayCommand(LaddaKunderAsync, () => KanLasaKunder);
        RensaCommand = new RelayCommand(RensaFormulär);
        SparaKommentarCommand = new AsyncRelayCommand(
            SparaKommentarAsync,
            () => KanHanteraKunder && HarValtKund);

        _ = LaddaKunderVidStartAsync();
    }


    //  PB-009 egenskaper för kund
    private bool _isPrivatkund = true;
    public bool IsPrivatkund
    {
        get => _isPrivatkund;
        set
        {
            if (SetProperty(ref _isPrivatkund, value))
            {
                OnPropertyChanged(nameof(IsForetagskund));
            }
        }
    }


    public bool IsForetagskund
    {
        get => !_isPrivatkund;
        set => IsPrivatkund = !value;
    }

    // Rabatttyp för dropdown
    private string _valdRabattTyp = "Avtal";
    public string ValdRabattTyp
    {
        get => _valdRabattTyp;
        set => SetProperty(ref _valdRabattTyp, value);
    }

    // Samling av rabatttyper för dropdown
    public ObservableCollection<string> RabattTyper { get; } = new()
    {
        "Företagsavtal", // Företagsavtal
        "Ny registrering", // för privatkund, ex. vid ny registrering
        "Kampanj" // vid kampanj eller manuell rabatt
    };

    // Formulärfält
    private string _fornamn = string.Empty;
    public string Fornamn { get => _fornamn; set => SetProperty(ref _fornamn, value); }

    private string _efternamn = string.Empty;
    public string Efternamn { get => _efternamn; set => SetProperty(ref _efternamn, value); }

    private string _foretagsnamn = string.Empty;
    public string Foretagsnamn { get => _foretagsnamn; set => SetProperty(ref _foretagsnamn, value); }

    private string _orgNr = string.Empty;
    public string OrgNr { get => _orgNr; set => SetProperty(ref _orgNr, value); }

    private string _kontaktperson = string.Empty;
    public string Kontaktperson { get => _kontaktperson; set => SetProperty(ref _kontaktperson, value); }

    private string _adress = string.Empty;
    public string Adress { get => _adress; set => SetProperty(ref _adress, value); }

    private string _postnummer = string.Empty;
    public string Postnummer { get => _postnummer; set => SetProperty(ref _postnummer, value); }

    private string _ort = string.Empty;
    public string Ort { get => _ort; set => SetProperty(ref _ort, value); }

    private string _telefon = string.Empty;
    public string Telefon { get => _telefon; set => SetProperty(ref _telefon, value); }

    private string _epost = string.Empty;
    public string Epost { get => _epost; set => SetProperty(ref _epost, value); }

    private decimal _kreditgrans = 0m;
    public decimal Kreditgrans { get => _kreditgrans; set => SetProperty(ref _kreditgrans, value); }

    private decimal _rabattProcent = 0m;
    public decimal RabattProcent { get => _rabattProcent; set => SetProperty(ref _rabattProcent, value); }

    private string _sökord = string.Empty;
    public string Sökord { get => _sökord; set => SetProperty(ref _sökord, value); }

    private string _statusMeddelande = string.Empty;
    public string StatusMeddelande { get => _statusMeddelande; set => SetProperty(ref _statusMeddelande, value); }

    // Vald kund i tabellen
    private KundDTO? _selectedKund;
    public KundDTO? SelectedKund
    {
        get => _selectedKund;
        set
        {
            if (SetProperty(ref _selectedKund, value))
            {
                ValdKundKommentar = value?.Kommentar ?? string.Empty;
                KommentarStatusMeddelande = string.Empty;
                OnPropertyChanged(nameof(HarValtKund));
                OppnaKundCommand.NotifyCanExecuteChanged();
                SparaKommentarCommand.NotifyCanExecuteChanged();
            }
        }
    }


    // egenskap som indikerar om en kund är vald i listan
    public bool HarValtKund => SelectedKund != null;

    private string _valdKundKommentar = string.Empty;
    public string ValdKundKommentar
    {
        get => _valdKundKommentar;
        set => SetProperty(ref _valdKundKommentar, value);
    }


    // Egenskap som används för att visa statusmeddelande när en kommentar sparas
    private string _kommentarStatusMeddelande = string.Empty;
    public string KommentarStatusMeddelande
    {
        get => _kommentarStatusMeddelande;
        set => SetProperty(ref _kommentarStatusMeddelande, value);
    }


    // PB-008: Historik för kunden som är öppnad i formuläret.
    public ObservableCollection<KundHistorikDTO> Historik { get; } = new();

    private KundHistorikDTO? _valdHistorik;
    public KundHistorikDTO? ValdHistorik
    {
        get => _valdHistorik;
        set
        {
            if (SetProperty(ref _valdHistorik, value))
            {
                OnPropertyChanged(nameof(HarValdHistorik));
            }
        }
    }

    public bool HarValdHistorik => ValdHistorik != null;

    private string _historikStatusMeddelande = string.Empty;
    public string HistorikStatusMeddelande
    {
        get => _historikStatusMeddelande;
        set => SetProperty(ref _historikStatusMeddelande, value);
    }


    // ObservableCollection som håller alla kunder som hämtas från databasen
    public ObservableCollection<KundDTO> Kunder { get; }

    public IAsyncRelayCommand SparaKundCommand { get; }
    public IAsyncRelayCommand OppnaKundCommand { get; }
    public IAsyncRelayCommand UppdateraHistorikCommand { get; }
    public IAsyncRelayCommand SökCommand { get; }
    public IRelayCommand RensaCommand { get; }
    public IAsyncRelayCommand SparaKommentarCommand { get; }


    // PB-006: Öppnar den markerade kundens uppgifter i formuläret.
    private async Task OppnaKundAsync()
    {
        if (!KanLasaKunder) return;

        if (SelectedKund == null) return;

        _oppnadKund = SelectedKund;

        IsPrivatkund = _oppnadKund.Kundtyp == "Privatkund";

        Fornamn = _oppnadKund.Fornamn;
        Efternamn = _oppnadKund.Efternamn;

        Foretagsnamn = IsPrivatkund
            ? string.Empty
            : _oppnadKund.NamnEllerForetagsnamn;

        OrgNr = _oppnadKund.Organisationsnummer ?? string.Empty;
        Kontaktperson = _oppnadKund.Kontaktperson ?? string.Empty;

        Adress = _oppnadKund.Gatuadress;
        Postnummer = _oppnadKund.Postnummer;
        Ort = _oppnadKund.Ort;
        Telefon = _oppnadKund.Telefonnummer;
        Epost = _oppnadKund.Epost;

        Kreditgrans = _oppnadKund.Kreditgrans;
        RabattProcent = _oppnadKund.RabattProcent;

        StatusMeddelande = string.Empty;
        UppdateraFormularlage();

        await LaddaHistorikAsync();
    }


    // Uppdaterar rubrik, formulärläge och sparknapp när en kund öppnas eller formuläret rensas.
    private void UppdateraFormularlage()
    {
        OnPropertyChanged(nameof(RedigerarKund));
        OnPropertyChanged(nameof(KanVisaKundformular));
        OnPropertyChanged(nameof(NyKund));
        OnPropertyChanged(nameof(KanAngeForetagsvillkor));
        OnPropertyChanged(nameof(FormularRubrik));
        OnPropertyChanged(nameof(SparaKnappText));
        OnPropertyChanged(nameof(HistorikRubrik));

        SparaKundCommand.NotifyCanExecuteChanged();
        UppdateraHistorikCommand.NotifyCanExecuteChanged();
    }


    // PB-008: Hämtar historiken och rensar detaljer från föregående laddning.
    private async Task LaddaHistorikAsync()
    {
        if (!KanLasaKunder) return;

        int laddningId = ++_historikLaddningId;

        Historik.Clear();
        ValdHistorik = null;
        HistorikStatusMeddelande = string.Empty;

        if (_oppnadKund == null) return;

        int kundId = _oppnadKund.KundID;
        HistorikStatusMeddelande = "Hämtar historik...";

        try
        {
            var lista = await _kundService.HamtaKundHistorikAsync(kundId);

            // Visa inte svaret om formuläret har rensats eller en annan laddning startat.
            if (laddningId != _historikLaddningId ||
                _oppnadKund?.KundID != kundId)
            {
                return;
            }

            foreach (var post in lista)
            {
                Historik.Add(post);
            }

            HistorikStatusMeddelande = lista.Count == 0
                ? "Kunden har inga registrerade bokningar eller uthyrningar."
                : string.Empty;
        }
        catch (Exception)
        {
            if (laddningId == _historikLaddningId &&
                _oppnadKund?.KundID == kundId)
            {
                HistorikStatusMeddelande =
                    "Historiken kunde inte hämtas. Försök uppdatera den igen.";
            }
        }
    }


    // metoden SparaKundAsync hanterar sparandet av en kund, antingen en privatkund eller företagskund, beroende på användarens val
    // Den använder KundService för att registrera kunden och uppdaterar statusmeddelandet baserat på resultatet.
    private async Task SparaKundAsync()
    {
        StatusMeddelande = string.Empty;

        if (!KanHanteraKunder || _inloggadAnvandare == null)
        {
            StatusMeddelande =
                "Du saknar behörighet att registrera eller ändra kunder.";
            return;
        }

        int? uppdateradKundId = _oppnadKund?.KundID;
        (bool lyckades, string meddelande) resultat;

        try
        {
            // PB-007: Skicka även versionen som följde med den öppnade kunden.
            if (uppdateradKundId.HasValue)
            {
                resultat = await _kundService.UppdateraKundAsync(
                    uppdateradKundId.Value,
                    _inloggadAnvandare!.AnvandareID,
                    Fornamn,
                    Efternamn,
                    Foretagsnamn,
                    OrgNr,
                    Kontaktperson,
                    Adress,
                    Postnummer,
                    Ort,
                    Telefon,
                    Epost,
                    _oppnadKund!.RowVersion);
            }
            else if (IsPrivatkund)
            {
                resultat = await _kundService.RegistreraPrivatkundAsync(
                    Fornamn, Efternamn, Adress, Postnummer,
                    Ort, Telefon, Epost);
            }
            else
            {
                resultat = await _kundService.RegistreraForetagskundAsync(
                    Foretagsnamn, OrgNr, Kontaktperson, Adress,
                    Postnummer, Ort, Telefon, Epost,
                    KanAngeForetagsvillkor ? Kreditgrans : 0m,
                    KanAngeForetagsvillkor ? RabattProcent : 0m);
            }
        }
        catch (Exception)
        {
            StatusMeddelande =
                "Kunden kunde inte sparas. Kontrollera anslutningen och försök igen.";
            return;
        }

        if (!resultat.lyckades)
        {
            StatusMeddelande = resultat.meddelande;
            return;
        }

        // Visa att sparningen lyckades även om omladdningen misslyckas.
        StatusMeddelande = resultat.meddelande;

        try
        {
            if (uppdateradKundId.HasValue)
            {
                await LaddaKunderAsync();

                SelectedKund = Kunder.FirstOrDefault(
                    k => k.KundID == uppdateradKundId.Value);

                // Ändrade uppgifter kan göra att kunden inte längre matchar sökningen.
                if (SelectedKund == null)
                {
                    Sökord = string.Empty;
                    await LaddaKunderAsync();

                    SelectedKund = Kunder.FirstOrDefault(
                        k => k.KundID == uppdateradKundId.Value);
                }

                if (SelectedKund != null)
                {
                    // Den omladdade kunden innehåller den nya RowVersion.
                    await OppnaKundAsync();
                }
                else
                {
                    RensaFormulär();
                }
            }
            else
            {
                RensaFormulär();
                await LaddaKunderAsync();
            }

            StatusMeddelande = resultat.meddelande;
        }
        catch (Exception)
        {
            StatusMeddelande = resultat.meddelande +
                " Kundlistan kunde inte uppdateras. Sök fram kunden igen.";
        }
    }


    // Metod för att spara kommentar för vald kund
    private async Task SparaKommentarAsync()
    {
        if (!KanHanteraKunder || _inloggadAnvandare == null)
        {
            KommentarStatusMeddelande = "Du saknar behörighet att ändra kundkommentarer.";
            return;
        }
        if (SelectedKund == null) return;

        int sparadKundId = SelectedKund.KundID;

        try
        {
            var resultat = await _kundService.UppdateraKundKommentarAsync(
                sparadKundId, ValdKundKommentar);

            if (resultat.Lyckades)
            {
                await LaddaKunderAsync();
                // Återmarkera kunden i listan så att den förblir vald
                SelectedKund = Kunder.FirstOrDefault(
                    k => k.KundID == sparadKundId);
            }

            KommentarStatusMeddelande = resultat.Meddelande;
        }
        catch (Exception)
        {
            KommentarStatusMeddelande =
                "Kommentaren kunde inte sparas eller kundlistan uppdateras. Sök fram kunden igen.";
        }
    }


    // Metod för att ladda kunder baserat på sökord
    private async Task LaddaKunderAsync()
    {
        if (!KanLasaKunder) return;

        try
        {
            var lista = await _kundService.HämtaKunderAsync(Sökord);
            SelectedKund = null;
            Kunder.Clear();
            foreach (var kund in lista) Kunder.Add(kund);
        }
        catch (UnauthorizedAccessException ex)
        {
            SelectedKund = null;
            Kunder.Clear();
            StatusMeddelande = ex.Message;
        }
        catch (Exception)
        {
            StatusMeddelande =
                "Kundlistan kunde inte hämtas. Kontrollera anslutningen.";
        }
    }


    // Hanterar fel vid den första laddningen av kundlistan.
    private async Task LaddaKunderVidStartAsync()
    {
        if (!KanLasaKunder) return;

        try
        {
            await LaddaKunderAsync();
        }
        catch (Exception)
        {
            StatusMeddelande =
                "Kundlistan kunde inte hämtas. Kontrollera anslutningen.";
        }
    }


    // RensaFormulär återställer alla formulärfält till sina standardvärden, vilket gör det möjligt för användaren att börja om med en ny kundregistrering.

    private void RensaFormulär()
    {
        _oppnadKund = null;

        // PB-008: Ignorera pågående historikladdning och rensa föregående kund.
        ++_historikLaddningId;
        Historik.Clear();
        ValdHistorik = null;
        HistorikStatusMeddelande = string.Empty;

        Fornamn = Efternamn = Foretagsnamn = OrgNr = Kontaktperson =
            Adress = Postnummer = Ort = Telefon = Epost = string.Empty;

        Kreditgrans = 0m;
        RabattProcent = 0m;
        ValdRabattTyp = "Avtal";
        StatusMeddelande = string.Empty;

        UppdateraFormularlage();
    }
}