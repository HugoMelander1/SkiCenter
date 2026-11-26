using AffarsLager;
using AffärsLager.DTO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed class SkidskoleViewModel : ObservableObject
{
    private readonly SkidskoleService _skidskoleService;
    private readonly InloggadAnvandare? _inloggadAnvandare;

    public bool KanHanteraSkidskola =>
        _inloggadAnvandare != null &&
        _inloggadAnvandare.AnvandareID > 0 &&
        BehorighetsRegler.HarBehorighet(
            _inloggadAnvandare.Roll,
            Behorighet.HanteraSkidskola);

    private int _deltagarlistaLaddningId;

    // PB-013: Väljer om deltagaren ska få en ny eller befintlig bokning.
    public BokningsvalViewModel Bokningsval { get; }

    // Privatlektionernas vymodell visas i en egen flik.
    public PrivatlektionViewModel? Privatlektion { get; }

    public bool HarPrivatlektion => Privatlektion != null;

    // Behåller vald flik när användaren lämnar och återvänder till skidskolan.
    private int _valdSkidskoleFlik;
    public int ValdSkidskoleFlik
    {
        get => _valdSkidskoleFlik;
        set => SetProperty(ref _valdSkidskoleFlik, value);
    }

    public SkidskoleViewModel(
        SkidskoleService skidskoleService,
        BokningsinnehallService bokningsinnehallService,
        InloggadAnvandare? anvandare = null,
        PrivatlektionViewModel? privatlektion = null)
    {
        _skidskoleService = skidskoleService;
        _inloggadAnvandare = anvandare;
        Privatlektion = privatlektion;

        Bokningsval = new BokningsvalViewModel(
            bokningsinnehallService);

        SkapaTillfalleCommand = new AsyncRelayCommand(
            SkapaTillfalleAsync,
            KanSkapaTillfalle);

        UppdateraCommand = new AsyncRelayCommand(
            LaddaAsync,
            () => KanHanteraSkidskola && !Arbetar);

        TilldelaLarareCommand = new AsyncRelayCommand(
            TilldelaLarareAsync,
            KanTilldelaLarare);

        SokKunderCommand = new AsyncRelayCommand(
            SokKunderAsync,
            () => KanAnvandaFormular);

        BokaDeltagareCommand = new AsyncRelayCommand(
            BokaDeltagareAsync,
            KanBokaDeltagare);

        UppdateraDeltagarlistaCommand = new AsyncRelayCommand(
            LaddaAsync,
            () => KanHanteraSkidskola && !Arbetar &&
                HarValtTillfalle &&
                !LaddarDeltagarlista);

        SparaOmbokningCommand = new AsyncRelayCommand(
            SparaOmbokningAsync,
            KanSparaOmbokning);

        UppdateraOmbokningsalternativCommand = new AsyncRelayCommand(
            UppdateraOmbokningsalternativAsync,
            () => KanHanteraSkidskola && !Arbetar && OmbokarDeltagare);

        AvbrytOmbokningCommand = new RelayCommand(
            AvbrytOmbokning,
            () => KanHanteraSkidskola && !Arbetar && OmbokarDeltagare);

        // PB-013: Bokningsvalets laddning och giltighet styr bokningsknappen.
        Bokningsval.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName ==
                nameof(BokningsvalViewModel.HarGiltigtVal))
            {
                BokaDeltagareCommand.NotifyCanExecuteChanged();
            }
        };

        _ = LaddaAsync();
    }

    public IReadOnlyList<string> PassAlternativ { get; } =
        new[] { "FM", "EM" };

    public IReadOnlyList<string> NivaAlternativ { get; } =
        new[] { "Grön", "Blå", "Röd", "Svart" };

    public ObservableCollection<SkidlarareDTO> Larare { get; } = new();

    public ObservableCollection<SkidskoletillfalleDTO> Tillfallen { get; }
        = new();

    public ObservableCollection<KundDTO> Kunder { get; } = new();

    public ObservableCollection<SkidskoleDeltagareDTO> Deltagarlista { get; }
        = new();

    public ObservableCollection<SkidskoletillfalleDTO> Ombokningsalternativ
    { get; } = new();

    private DateTime? _valtDatum = DateTime.Today;
    public DateTime? ValtDatum
    {
        get => _valtDatum;
        set
        {
            if (SetProperty(ref _valtDatum, value))
            {
                SkapaTillfalleCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _valtPass = "FM";
    public string ValtPass
    {
        get => _valtPass;
        set
        {
            if (SetProperty(ref _valtPass, value))
            {
                SkapaTillfalleCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _valdNiva = "Grön";
    public string ValdNiva
    {
        get => _valdNiva;
        set
        {
            if (SetProperty(ref _valdNiva, value))
            {
                SkapaTillfalleCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private SkidlarareDTO? _valdLarare;
    public SkidlarareDTO? ValdLarare
    {
        get => _valdLarare;
        set
        {
            if (SetProperty(ref _valdLarare, value))
            {
                SkapaTillfalleCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private bool _visaAllaDatum;
    public bool VisaAllaDatum
    {
        get => _visaAllaDatum;
        set => SetProperty(ref _visaAllaDatum, value);
    }

    private SkidskoletillfalleDTO? _valtTillfalle;
    public SkidskoletillfalleDTO? ValtTillfalle
    {
        get => _valtTillfalle;
        set
        {
            if (SetProperty(ref _valtTillfalle, value))
            {
                OnPropertyChanged(nameof(HarValtTillfalle));
                OnPropertyChanged(nameof(ValtTillfalleText));

                ValdDeltagarNiva = value?.NivaNamn ?? "Grön";

                ValdTilldelningsLarare = value == null
                    ? null
                    : Larare.FirstOrDefault(
                        l => l.SkidlarareID == value.SkidlarareID);

                TilldelaLarareCommand.NotifyCanExecuteChanged();
                BokaDeltagareCommand.NotifyCanExecuteChanged();
                UppdateraDeltagarlistaCommand.NotifyCanExecuteChanged();

                _ = LaddaDeltagarlistaAsync();
            }
        }
    }

    public bool HarValtTillfalle => ValtTillfalle != null;

    public string ValtTillfalleText => ValtTillfalle == null
        ? "Inget tillfälle valt."
        : $"{ValtTillfalle.StartDatumTid:yyyy-MM-dd}, " +
          $"{ValtTillfalle.Pass}, {ValtTillfalle.NivaNamn}";

    // PB-030: Separat lärarval för tillfället som är markerat i listan.
    private SkidlarareDTO? _valdTilldelningsLarare;
    public SkidlarareDTO? ValdTilldelningsLarare
    {
        get => _valdTilldelningsLarare;
        set
        {
            if (SetProperty(ref _valdTilldelningsLarare, value))
            {
                TilldelaLarareCommand.NotifyCanExecuteChanged();
            }
        }
    }

    // PB-031: Kundval och uppgifter för den individuella deltagaren.
    private string _kundSokord = string.Empty;
    public string KundSokord
    {
        get => _kundSokord;
        set => SetProperty(ref _kundSokord, value);
    }

    private KundDTO? _valdKund;
    public KundDTO? ValdKund
    {
        get => _valdKund;
        set
        {
            if (SetProperty(ref _valdKund, value))
            {
                // PB-013: Rensar tidigare bokningsval och hämtar kundens bokningar.
                _ = Bokningsval.LaddaForKundAsync(value?.KundID);

                BokaDeltagareCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _deltagarFornamn = string.Empty;
    public string DeltagarFornamn
    {
        get => _deltagarFornamn;
        set
        {
            if (SetProperty(ref _deltagarFornamn, value))
            {
                BokaDeltagareCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _deltagarEfternamn = string.Empty;
    public string DeltagarEfternamn
    {
        get => _deltagarEfternamn;
        set
        {
            if (SetProperty(ref _deltagarEfternamn, value))
            {
                BokaDeltagareCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private DateTime? _deltagarFodelsedatum;
    public DateTime? DeltagarFodelsedatum
    {
        get => _deltagarFodelsedatum;
        set => SetProperty(ref _deltagarFodelsedatum, value);
    }

    private string _valdDeltagarNiva = "Grön";
    public string ValdDeltagarNiva
    {
        get => _valdDeltagarNiva;
        set
        {
            if (SetProperty(ref _valdDeltagarNiva, value))
            {
                BokaDeltagareCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _deltagarStatusMeddelande = string.Empty;
    public string DeltagarStatusMeddelande
    {
        get => _deltagarStatusMeddelande;
        private set => SetProperty(ref _deltagarStatusMeddelande, value);
    }

    private bool _harDeltagarFel;
    public bool HarDeltagarFel
    {
        get => _harDeltagarFel;
        private set => SetProperty(ref _harDeltagarFel, value);
    }

    // PB-032: Separat laddningsstatus och felmeddelande för deltagarlistan.
    private string _deltagarlistaStatusMeddelande = string.Empty;
    public string DeltagarlistaStatusMeddelande
    {
        get => _deltagarlistaStatusMeddelande;
        private set => SetProperty(
            ref _deltagarlistaStatusMeddelande,
            value);
    }

    private bool _harDeltagarlistaFel;
    public bool HarDeltagarlistaFel
    {
        get => _harDeltagarlistaFel;
        private set => SetProperty(ref _harDeltagarlistaFel, value);
    }

    private bool _laddarDeltagarlista;
    public bool LaddarDeltagarlista
    {
        get => _laddarDeltagarlista;
        private set
        {
            if (SetProperty(ref _laddarDeltagarlista, value))
            {
                UppdateraDeltagarlistaCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _statusMeddelande = string.Empty;
    public string StatusMeddelande
    {
        get => _statusMeddelande;
        set => SetProperty(ref _statusMeddelande, value);
    }

    private bool _harFel;
    public bool HarFel
    {
        get => _harFel;
        private set => SetProperty(ref _harFel, value);
    }

    private bool _arbetar;
    public bool Arbetar
    {
        get => _arbetar;
        private set
        {
            if (SetProperty(ref _arbetar, value))
            {
                UppdateraFormularOchKommandon();
            }
        }
    }

    public bool KanAnvandaFormular =>
        KanHanteraSkidskola && !Arbetar && !OmbokarDeltagare;

    public bool KanAnvandaOmbokningsformular =>
        KanHanteraSkidskola && !Arbetar && OmbokarDeltagare;

    public IAsyncRelayCommand SkapaTillfalleCommand { get; }

    public IAsyncRelayCommand UppdateraCommand { get; }

    public IAsyncRelayCommand TilldelaLarareCommand { get; }

    public IAsyncRelayCommand SokKunderCommand { get; }

    public IAsyncRelayCommand BokaDeltagareCommand { get; }

    public IAsyncRelayCommand UppdateraDeltagarlistaCommand { get; }

    public IAsyncRelayCommand SparaOmbokningCommand { get; }

    public IAsyncRelayCommand UppdateraOmbokningsalternativCommand { get; }

    public IRelayCommand AvbrytOmbokningCommand { get; }

    #region Ombokning av gruppskidskola

    private SkidskoleOmbokningDTO? _ombokningsunderlag;

    public bool OmbokarDeltagare => _ombokningsunderlag != null;

    public string OmbokningsText => _ombokningsunderlag == null
        ? string.Empty
        : $"Bokning {_ombokningsunderlag.Bokningsnummer}\n" +
          $"Deltagare: {_ombokningsunderlag.Deltagarnamn}\n" +
          $"Nivå: {_ombokningsunderlag.NivaNamn}\n" +
          $"Nuvarande lektion: " +
          $"{_ombokningsunderlag.StartDatumTid:yyyy-MM-dd HH:mm} - " +
          $"{_ombokningsunderlag.SlutDatumTid:HH:mm}\n" +
          $"Nuvarande radbelopp: {_ombokningsunderlag.Radbelopp:N2} kr";

    private SkidskoletillfalleDTO? _valtOmbokningstillfalle;
    public SkidskoletillfalleDTO? ValtOmbokningstillfalle
    {
        get => _valtOmbokningstillfalle;
        set
        {
            if (SetProperty(ref _valtOmbokningstillfalle, value))
            {
                SparaOmbokningCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _ombokningsStatusMeddelande = string.Empty;
    public string OmbokningsStatusMeddelande
    {
        get => _ombokningsStatusMeddelande;
        private set => SetProperty(
            ref _ombokningsStatusMeddelande,
            value);
    }

    private bool _harOmbokningsFel;
    public bool HarOmbokningsFel
    {
        get => _harOmbokningsFel;
        private set => SetProperty(ref _harOmbokningsFel, value);
    }

    private void VisaOmbokningsStatus(
        string meddelande,
        bool harFel = false)
    {
        HarOmbokningsFel = harFel;
        OmbokningsStatusMeddelande = meddelande;
    }

    private bool KanSparaOmbokning()
    {
        return KanHanteraSkidskola && !Arbetar &&
            _ombokningsunderlag != null &&
            ValtOmbokningstillfalle != null &&
            Ombokningsalternativ.Contains(ValtOmbokningstillfalle) &&
            ValtOmbokningstillfalle.Niva == _ombokningsunderlag.Niva &&
            ValtOmbokningstillfalle.StartDatumTid > DateTime.Now &&
            ValtOmbokningstillfalle.LedigaPlatser > 0;
    }

    // Navigeringen anropar denna metod från bokningsöversikten.
    public async Task OppnaForOmbokningAsync(
        int bokningId,
        int bokningsradId)
    {
        if (!KanHanteraSkidskola)
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet att hantera skidskola och privatlektioner.");
        }

        if (Arbetar)
        {
            throw new InvalidOperationException(
                "Skidskolan arbetar redan. Försök igen när den är klar.");
        }

        Arbetar = true;

        try
        {
            // Läs allt innan ett eventuellt tidigare ändringsläge ersätts.
            var underlag =
                await _skidskoleService.HamtaOmbokningsunderlagAsync(
                    bokningId,
                    bokningsradId);

            var alternativ =
                await _skidskoleService.HamtaOmbokningsalternativAsync(
                    bokningId,
                    bokningsradId);

            _ombokningsunderlag = underlag;

            ValtOmbokningstillfalle = null;
            Ombokningsalternativ.Clear();

            foreach (var tillfalle in alternativ)
            {
                Ombokningsalternativ.Add(tillfalle);
            }

            // Ombokning av gruppskidskola ska öppna gruppfliken.
            ValdSkidskoleFlik = 0;

            UppdateraFormularOchKommandon();

            VisaOmbokningsStatus(alternativ.Count == 0
                ? "Inga andra lediga tillfällen på samma nivå hittades."
                : $"{alternativ.Count} möjliga tillfällen hittades.");
        }
        finally
        {
            Arbetar = false;
        }
    }

    private async Task UppdateraOmbokningsalternativAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        if (Arbetar || _ombokningsunderlag == null)
            return;

        var underlag = _ombokningsunderlag;
        int? valtId = ValtOmbokningstillfalle?.SkidskoletillfalleID;

        Arbetar = true;
        VisaOmbokningsStatus("Hämtar möjliga tillfällen...");

        try
        {
            var alternativ =
                await _skidskoleService.HamtaOmbokningsalternativAsync(
                    underlag.BokningID,
                    underlag.BokningsradID);

            ValtOmbokningstillfalle = null;
            Ombokningsalternativ.Clear();

            foreach (var tillfalle in alternativ)
            {
                Ombokningsalternativ.Add(tillfalle);
            }

            ValtOmbokningstillfalle = Ombokningsalternativ.FirstOrDefault(
                t => t.SkidskoletillfalleID == valtId);

            // Behåll ursprunglig postversion.
            // En ändrad källpost måste öppnas på nytt före sparning.
            VisaOmbokningsStatus(alternativ.Count == 0
                ? "Inga andra lediga tillfällen på samma nivå hittades."
                : $"{alternativ.Count} möjliga tillfällen hittades.");
        }
        catch (ArgumentException ex)
        {
            VisaOmbokningsStatus(ex.Message, true);
        }
        catch (InvalidOperationException ex)
        {
            VisaOmbokningsStatus(ex.Message, true);
        }
        catch (Exception)
        {
            VisaOmbokningsStatus(
                "Tillfällena kunde inte hämtas. Försök uppdatera igen.",
                true);
        }
        finally
        {
            Arbetar = false;
        }
    }

    private void AvslutaOmbokning()
    {
        _ombokningsunderlag = null;
        ValtOmbokningstillfalle = null;
        Ombokningsalternativ.Clear();

        VisaOmbokningsStatus(string.Empty);
        UppdateraFormularOchKommandon();
    }

    private void AvbrytOmbokning()
    {
        if (Arbetar)
            return;

        AvslutaOmbokning();

        VisaStatus(
            "Ombokningsläget har stängts. Inga ändringar har sparats.");
    }

    private async Task SparaOmbokningAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        if (!KanSparaOmbokning())
            return;

        var underlag = _ombokningsunderlag!;
        var nyttTillfalle = ValtOmbokningstillfalle!;

        Arbetar = true;
        VisaOmbokningsStatus("Sparar ombokningen...");

        try
        {
            var resultat = await _skidskoleService.OmbokaDeltagareAsync(
                underlag.BokningID,
                underlag.BokningsradID,
                nyttTillfalle.SkidskoletillfalleID,
                underlag.RowVersion);

            if (!resultat.Lyckades)
            {
                VisaOmbokningsStatus(resultat.Meddelande, true);
                return;
            }

            AvslutaOmbokning();
            VisaStatus(resultat.Meddelande);

            // Visa det nya tillfället och dess deltagarlista efter flytten.
            try
            {
                ValtDatum = nyttTillfalle.StartDatumTid.Date;

                await HamtaDataAsync();

                ValtTillfalle = Tillfallen.FirstOrDefault(t =>
                    t.SkidskoletillfalleID ==
                        nyttTillfalle.SkidskoletillfalleID);
            }
            catch (Exception)
            {
                VisaStatus(
                    resultat.Meddelande +
                    " Listan kunde inte uppdateras. Tryck på Uppdatera.",
                    true);
            }
        }
        catch (Exception)
        {
            VisaOmbokningsStatus(
                "Ombokningen kunde inte bekräftas. " +
                "Kontrollera bokningsposten i översikten innan du försöker igen.",
                true);
        }
        finally
        {
            Arbetar = false;
        }
    }

    #endregion

    private void UppdateraFormularOchKommandon()
    {
        OnPropertyChanged(nameof(KanAnvandaFormular));
        OnPropertyChanged(nameof(KanAnvandaOmbokningsformular));
        OnPropertyChanged(nameof(OmbokarDeltagare));
        OnPropertyChanged(nameof(OmbokningsText));

        SkapaTillfalleCommand.NotifyCanExecuteChanged();
        UppdateraCommand.NotifyCanExecuteChanged();
        TilldelaLarareCommand.NotifyCanExecuteChanged();
        SokKunderCommand.NotifyCanExecuteChanged();
        BokaDeltagareCommand.NotifyCanExecuteChanged();
        UppdateraDeltagarlistaCommand.NotifyCanExecuteChanged();

        SparaOmbokningCommand.NotifyCanExecuteChanged();
        UppdateraOmbokningsalternativCommand.NotifyCanExecuteChanged();
        AvbrytOmbokningCommand.NotifyCanExecuteChanged();
    }

    // Vyn väljer färg utifrån om meddelandet är ett fel.
    private void VisaStatus(string meddelande, bool harFel = false)
    {
        HarFel = harFel;
        StatusMeddelande = meddelande;
    }

    private void VisaDeltagarStatus(
        string meddelande,
        bool harFel = false)
    {
        HarDeltagarFel = harFel;
        DeltagarStatusMeddelande = meddelande;
    }

    private void VisaDeltagarlistaStatus(
        string meddelande,
        bool harFel = false)
    {
        HarDeltagarlistaFel = harFel;
        DeltagarlistaStatusMeddelande = meddelande;
    }

    private bool KanSkapaTillfalle()
    {
        return KanAnvandaFormular &&
            ValtDatum.HasValue &&
            PassAlternativ.Contains(ValtPass) &&
            NivaAlternativ.Contains(ValdNiva) &&
            ValdLarare != null;
    }

    private bool KanTilldelaLarare()
    {
        return KanAnvandaFormular &&
            ValtTillfalle != null &&
            ValtTillfalle.Status != "INSTALLD" &&
            ValdTilldelningsLarare != null;
    }

    private bool KanBokaDeltagare()
    {
        return KanAnvandaFormular &&
            _inloggadAnvandare != null &&
            ValtTillfalle != null &&
            (ValtTillfalle.Status == "PLANERAD" ||
                ValtTillfalle.Status == "FULLBOKAD") &&
            ValdKund != null &&
            Bokningsval.HarGiltigtVal &&
            !string.IsNullOrWhiteSpace(DeltagarFornamn) &&
            !string.IsNullOrWhiteSpace(DeltagarEfternamn) &&
            NivaAlternativ.Contains(ValdDeltagarNiva);
    }

    // Laddar aktiva lärare och tillfällen för valt datum, eller alla datum.
    private async Task LaddaAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        if (Arbetar) return;

        if (!VisaAllaDatum && !ValtDatum.HasValue)
        {
            VisaStatus(
                "Välj ett datum eller markera Alla datum.",
                true);
            return;
        }

        Arbetar = true;
        VisaStatus("Hämtar skidskoletillfällen...");

        try
        {
            await HamtaDataAsync();

            VisaStatus(Tillfallen.Count == 0
                ? "Inga grupptillfällen hittades."
                : $"{Tillfallen.Count} grupptillfällen hittades.");
        }
        catch (Exception)
        {
            VisaStatus(
                "Skidskolan kunde inte hämtas. Kontrollera anslutningen och försök igen.",
                true);
        }
        finally
        {
            Arbetar = false;
        }
    }

    // PB-029: Skapar ett dagspass. Servicen kontrollerar även lärar- och gruppkonflikter.
    private async Task SkapaTillfalleAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        if (Arbetar) return;

        if (!KanSkapaTillfalle())
        {
            VisaStatus(
                "Välj datum, pass, nivå och skidlärare.",
                true);
            return;
        }

        DateTime datum = ValtDatum!.Value.Date;
        string pass = ValtPass;
        string niva = ValdNiva;
        int larareId = ValdLarare!.SkidlarareID;

        Arbetar = true;
        VisaStatus("Skapar skidskoletillfälle...");

        try
        {
            var resultat = await _skidskoleService.SkapaGrupptillfalleAsync(
                datum,
                pass,
                niva,
                larareId);

            VisaStatus(
                resultat.Meddelande,
                !resultat.Lyckades);

            if (!resultat.Lyckades) return;

            // Sparningen har lyckats även om efterföljande omladdning misslyckas.
            try
            {
                await HamtaDataAsync();

                ValtTillfalle = Tillfallen
                    .Where(t =>
                        t.StartDatumTid.Date == datum &&
                        t.Pass == pass &&
                        t.NivaNamn == niva &&
                        t.Status == "PLANERAD" &&
                        t.SkidlarareID == larareId)
                    .OrderByDescending(t => t.SkidskoletillfalleID)
                    .FirstOrDefault();
            }
            catch (Exception)
            {
                VisaStatus(
                    resultat.Meddelande +
                    " Listan kunde inte uppdateras. Tryck på Uppdatera innan du försöker skapa fler tillfällen.",
                    true);
            }
        }
        catch (Exception)
        {
            VisaStatus(
                "Tillfället kunde inte skapas. Kontrollera anslutningen och uppdatera listan innan du försöker igen.",
                true);
        }
        finally
        {
            Arbetar = false;
        }
    }

    // PB-030: Byter lärare på tillfället som är markerat i listan.
    private async Task TilldelaLarareAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        if (Arbetar) return;

        if (!KanTilldelaLarare())
        {
            VisaStatus(
                "Välj ett tillfälle som inte är inställt och en skidlärare.",
                true);
            return;
        }

        var tillfalle = ValtTillfalle!;
        int larareId = ValdTilldelningsLarare!.SkidlarareID;

        Arbetar = true;
        VisaStatus("Tilldelar skidlärare...");

        try
        {
            var resultat = await _skidskoleService.TilldelaLarareAsync(
                tillfalle.SkidskoletillfalleID,
                larareId,
                tillfalle.RowVersion);

            VisaStatus(
                resultat.Meddelande,
                !resultat.Lyckades);

            if (!resultat.Lyckades) return;

            // Omladdningen hämtar även den nya RowVersion efter sparningen.
            try
            {
                await HamtaDataAsync();
            }
            catch (Exception)
            {
                VisaStatus(
                    resultat.Meddelande +
                    " Listan kunde inte uppdateras. Tryck på Uppdatera innan du gör fler ändringar.",
                    true);
            }
        }
        catch (Exception)
        {
            VisaStatus(
                "Läraren kunde inte tilldelas. Kontrollera anslutningen och uppdatera listan innan du försöker igen.",
                true);
        }
        finally
        {
            Arbetar = false;
        }
    }

    // PB-031: Söker fram kunden som ska stå på deltagarens bokning.
    private async Task SokKunderAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        if (!KanAnvandaFormular) return;

        Arbetar = true;
        VisaDeltagarStatus("Söker kunder...");

        try
        {
            int? kundId = ValdKund?.KundID;

            var lista = await _skidskoleService.HamtaKunderAsync(
                KundSokord);

            ValdKund = null;
            Kunder.Clear();

            foreach (var kund in lista)
            {
                Kunder.Add(kund);
            }

            ValdKund = Kunder.FirstOrDefault(
                k => k.KundID == kundId);

            VisaDeltagarStatus(lista.Count == 0
                ? "Inga kunder hittades."
                : $"{lista.Count} kunder hittades.");
        }
        catch (Exception)
        {
            VisaDeltagarStatus(
                "Kunderna kunde inte hämtas. Kontrollera anslutningen och försök igen.",
                true);
        }
        finally
        {
            Arbetar = false;
        }
    }

    // PB-031: Bokar en person. Pris, kundstatus, nivå och kapacitet kontrolleras av servicen.
    private async Task BokaDeltagareAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        if (Arbetar) return;

        if (!KanBokaDeltagare())
        {
            VisaDeltagarStatus(
                "Välj ett bokningsbart tillfälle, en kund, ett giltigt bokningsval samt deltagarens namn och nivå. En inloggad användare krävs.",
                true);
            return;
        }

        int tillfalleId = ValtTillfalle!.SkidskoletillfalleID;
        int kundId = ValdKund!.KundID;
        int anvandareId = _inloggadAnvandare!.AnvandareID;

        string fornamn = DeltagarFornamn;
        string efternamn = DeltagarEfternamn;
        DateTime? fodelsedatum = DeltagarFodelsedatum;
        string niva = ValdDeltagarNiva;

        // PB-013: Ta en ögonblicksbild av bokningsvalet före sparning.
        int? befintligBokningId = Bokningsval.BefintligBokningId;

        Arbetar = true;
        VisaDeltagarStatus("Bokar deltagare...");

        try
        {
            var resultat = await _skidskoleService.BokaDeltagareAsync(
                tillfalleId,
                kundId,
                anvandareId,
                fornamn,
                efternamn,
                fodelsedatum,
                niva,
                befintligBokningId);

            VisaDeltagarStatus(
                resultat.Meddelande,
                !resultat.Lyckades);

            if (!resultat.Lyckades) return;

            // Behåll kund och tillfälle för nästa deltagare, men rensa personuppgifterna.
            DeltagarFornamn = string.Empty;
            DeltagarEfternamn = string.Empty;
            DeltagarFodelsedatum = null;

            try
            {
                await HamtaDataAsync();
            }
            catch (Exception)
            {
                VisaDeltagarStatus(
                    resultat.Meddelande +
                    " Listan kunde inte uppdateras. Tryck på Uppdatera innan du bokar fler deltagare.",
                    true);
            }
        }
        catch (Exception)
        {
            VisaDeltagarStatus(
                "Deltagaren kunde inte bokas. Kontrollera anslutningen och uppdatera listan innan du försöker igen.",
                true);
        }
        finally
        {
            Arbetar = false;
        }
    }

    // PB-032: Ett laddningsnummer skiljer samtidiga laddningar för olika tillfällen.
    private async Task LaddaDeltagarlistaAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        int laddningId = ++_deltagarlistaLaddningId;

        Deltagarlista.Clear();
        VisaDeltagarlistaStatus(string.Empty);

        if (ValtTillfalle == null)
        {
            LaddarDeltagarlista = false;
            return;
        }

        int tillfalleId = ValtTillfalle.SkidskoletillfalleID;

        LaddarDeltagarlista = true;
        VisaDeltagarlistaStatus("Hämtar deltagarlista...");

        try
        {
            var lista = await _skidskoleService.HamtaDeltagarlistaAsync(
                tillfalleId);

            if (laddningId != _deltagarlistaLaddningId ||
                ValtTillfalle?.SkidskoletillfalleID != tillfalleId)
            {
                return;
            }

            foreach (var deltagare in lista)
            {
                Deltagarlista.Add(deltagare);
            }

            VisaDeltagarlistaStatus(lista.Count == 0
                ? "Inga deltagare är registrerade på tillfället."
                : $"{lista.Count} deltagare visas.");
        }
        catch (Exception)
        {
            if (laddningId == _deltagarlistaLaddningId &&
                ValtTillfalle?.SkidskoletillfalleID == tillfalleId)
            {
                VisaDeltagarlistaStatus(
                    "Deltagarlistan kunde inte hämtas. Försök uppdatera den igen.",
                    true);
            }
        }
        finally
        {
            if (laddningId == _deltagarlistaLaddningId)
            {
                LaddarDeltagarlista = false;
            }
        }
    }

    // Behåller markeringar när posterna fortfarande finns efter omladdningen.
    private async Task HamtaDataAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        int? larareId = ValdLarare?.SkidlarareID;
        int? tillfalleId = ValtTillfalle?.SkidskoletillfalleID;

        DateTime? datumFilter = VisaAllaDatum
            ? null
            : ValtDatum?.Date;

        var larare = await _skidskoleService.HamtaAktivaLarareAsync();

        var tillfallen = await _skidskoleService.HamtaGrupptillfallenAsync(
            datumFilter);

        ValdLarare = null;
        Larare.Clear();

        foreach (var lararePost in larare)
        {
            Larare.Add(lararePost);
        }

        ValdLarare = Larare.FirstOrDefault(
            l => l.SkidlarareID == larareId);

        ValtTillfalle = null;
        Tillfallen.Clear();

        foreach (var tillfalle in tillfallen)
        {
            Tillfallen.Add(tillfalle);
        }

        ValtTillfalle = Tillfallen.FirstOrDefault(
            t => t.SkidskoletillfalleID == tillfalleId);
    }
}