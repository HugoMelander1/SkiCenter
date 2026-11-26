using AffarsLager;
using AffärsLager.DTO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EntitetsLager.Database;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using static AffarsLager.UtrustningsService;

namespace PresentationsLager.ViewModels;

public sealed partial class UtrustningViewModel : ObservableObject
{
    private readonly UtrustningsService _service;

    private readonly InloggadAnvandare? _inloggadAnvandare;

    public bool KanHanteraUtrustning =>
        BehorighetsRegler.HarBehorighet(
            _inloggadAnvandare?.Roll,
            Behorighet.HanteraUtrustning);

    // PB-013: Gemensamt bokningsval för kundens nya eller befintliga bokning.
    public BokningsvalViewModel Bokningsval { get; }

    private UtrustningspostDTO? _redigeradPost;

    public bool RedigerarUtrustning => _redigeradPost != null;

    public bool KanValjaKundOchBokning =>
        !Arbetar && !RedigerarUtrustning;

    public string BokaKnappText => RedigerarUtrustning
        ? "Spara ändringar"
        : "Boka vald utrustning";

    public string RedigeringsText => _redigeradPost == null
        ? string.Empty
        : $"Ändrar utrustningspost på bokning " +
          $"{_redigeradPost.Bokningsnummer}. " +
          $"Tidigare exemplar: {_redigeradPost.Inventarienummer}. " +
          $"Tidigare radbelopp: {_redigeradPost.Radbelopp:N2} kr.";

    #region PB-027 Körkortskontroll för skoter

    private bool _korkortUppvisat;

    public bool KorkortUppvisat
    {
        get => _korkortUppvisat;
        set
        {
            if (SetProperty(ref _korkortUppvisat, value))
            {
                LamnaUtCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool ArSkoterSelected
    {
        get
        {
            var enhetKategori = ValdStatusEnhet?.Utrustningstyp?.Kategori?.Trim();
            if (enhetKategori?.Equals("SKOTER", StringComparison.OrdinalIgnoreCase) == true)
                return true;

            var enhetNamn = ValdStatusEnhet?.Utrustningstyp?.Namn;
            if (enhetNamn != null && enhetNamn.Contains("skoter", StringComparison.OrdinalIgnoreCase))
                return true;

            return false;
        }
    }

    #endregion

    #region Konstruktor och kommandon

    public UtrustningViewModel(
        UtrustningsService service,
        BokningsinnehallService bokningsinnehallService,
        InloggadAnvandare? anvandare = null)
    {
        _service = service;
        _inloggadAnvandare = anvandare;
        SokAterlamningskunderCommand = new AsyncRelayCommand(
            SokAterlamningskunderAsync, () => KanValjaAterlamning);
        UppdateraAterlamningskundCommand = new AsyncRelayCommand(
            LaddaKundensAterlamningarAsync,
            () => KanValjaAterlamning && ValdAterlamningskund != null);
        RegistreraAterlamningCommand = new AsyncRelayCommand(
            RegistreraAterlamningAsync, KanRegistreraAterlamning);
        _ekonomiAnvandareId = anvandare?.AnvandareID ?? 0;
        UppdateraUtlamningarCommand = new AsyncRelayCommand(
            LaddaUtlamningarAsync, () => !Arbetar && !LaddarUtlamningar);

        // PB-024 / PB-025 / PB-027
        LamnaUtCommand = new AsyncRelayCommand(LamnaUtAsync, KanLamnaUt);
        AterlamnaCommand = new AsyncRelayCommand(AterlamnaAsync, KanAterlamna);

        // PB-026
        AndraStatusCommand = new AsyncRelayCommand(
            AndraStatusAsync, KanAndraStatus);

        Bokningsval = new BokningsvalViewModel(
            bokningsinnehallService);

        SparaCommand =
            new AsyncRelayCommand(SparaAsync, KanUtfora);

        SokCommand =
            new AsyncRelayCommand(SokAsync, KanUtfora);

        HamtaLedigaCommand =
            new AsyncRelayCommand(HamtaLedigaAsync, KanUtfora);

        BokaCommand =
            new AsyncRelayCommand(BokaAsync, KanBoka);

        AvbrytAndringCommand = new RelayCommand(
            AvbrytAndring,
            () => !Arbetar && RedigerarUtrustning);

        Bokningsval.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName ==
                nameof(BokningsvalViewModel.HarGiltigtVal))
            {
                BokaCommand.NotifyCanExecuteChanged();
            }
        };
    }

    public IAsyncRelayCommand SparaCommand { get; }
    public IAsyncRelayCommand SokCommand { get; }
    public IAsyncRelayCommand HamtaLedigaCommand { get; }
    public IAsyncRelayCommand BokaCommand { get; }
    public IRelayCommand AvbrytAndringCommand { get; }

    // PB-026
    public IAsyncRelayCommand AndraStatusCommand { get; }

    // PB-024 och PB-025 Utlämning och Återlämning
    public IAsyncRelayCommand LamnaUtCommand { get; }
    public IAsyncRelayCommand AterlamnaCommand { get; }

    private bool KanUtfora()
    {
        return !Arbetar;
    }

    private bool KanBoka()
    {
        if (Arbetar ||
            ValdKund == null ||
            !FranDatum.HasValue ||
            !TillDatum.HasValue ||
            FranDatum.Value >= TillDatum.Value ||
            string.IsNullOrWhiteSpace(ValdKategori) ||
            ValdEnhet == null ||
            !LedigaEnheter.Contains(ValdEnhet))
        {
            return false;
        }

        if (_redigeradPost != null)
        {
            return ValdKund.KundID == _redigeradPost.KundID;
        }

        return Bokningsval.HarGiltigtVal;
    }

    private void UppdateraRedigeringslage()
    {
        OnPropertyChanged(nameof(RedigerarUtrustning));
        OnPropertyChanged(nameof(KanValjaKundOchBokning));
        OnPropertyChanged(nameof(BokaKnappText));
        OnPropertyChanged(nameof(RedigeringsText));

        BokaCommand.NotifyCanExecuteChanged();
        AvbrytAndringCommand.NotifyCanExecuteChanged();
    }

    #endregion



    #region Listor
    public ObservableCollection<Utrustningstyp> Typer { get; } = new();

    public ObservableCollection<Utrustningsenhet> Enheter { get; } = new();

    public ObservableCollection<Utrustningsenhet> LedigaEnheter { get; }
        = new();

    public ObservableCollection<UtrustningsKundDTO> Kunder { get; } = new();

    public ObservableCollection<string> Kategorier { get; } = new();

    #endregion

    #region Registrering av utrustning

    private Utrustningstyp? _valdTyp;

    public Utrustningstyp? ValdTyp
    {
        get => _valdTyp;
        set => SetProperty(ref _valdTyp, value);
    }

    private string _inventarienummer = string.Empty;

    public string Inventarienummer
    {
        get => _inventarienummer;
        set => SetProperty(ref _inventarienummer, value);
    }

    private string _langdText = string.Empty;

    public string LangdText
    {
        get => _langdText;
        set => SetProperty(ref _langdText, value);
    }

    private string _storlek = string.Empty;

    public string Storlek
    {
        get => _storlek;
        set => SetProperty(ref _storlek, value);
    }

    #endregion

    #region Kund, kategori och hyresperiod

    private UtrustningsKundDTO? _valdKund;

    public UtrustningsKundDTO? ValdKund
    {
        get => _valdKund;
        set
        {
            if (SetProperty(ref _valdKund, value))
            {
                _ = Bokningsval.LaddaForKundAsync(
                    RedigerarUtrustning ? null : value?.KundID);

                BokaCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string? _valdKategori;

    public string? ValdKategori
    {
        get => _valdKategori;
        set
        {
            if (SetProperty(ref _valdKategori, value))
            {
                TomLedigaEnheter();
                OnPropertyChanged(nameof(ArSkoterSelected));
            }
        }
    }

    private DateTime? _franDatum = DateTime.Today.AddDays(1);

    public DateTime? FranDatum
    {
        get => _franDatum;
        set
        {
            if (SetProperty(ref _franDatum, value))
            {
                TomLedigaEnheter();
            }
        }
    }

    private DateTime? _tillDatum = DateTime.Today.AddDays(2);

    public DateTime? TillDatum
    {
        get => _tillDatum;
        set
        {
            if (SetProperty(ref _tillDatum, value))
            {
                TomLedigaEnheter();
            }
        }
    }

    private Utrustningsenhet? _valdEnhet;

    public Utrustningsenhet? ValdEnhet
    {
        get => _valdEnhet;
        set
        {
            if (SetProperty(ref _valdEnhet, value))
            {
                BokaCommand.NotifyCanExecuteChanged();
            }
        }
    }

    #endregion

    #region Sökning och status

    private string _soktext = string.Empty;

    public string Soktext
    {
        get => _soktext;
        set => SetProperty(ref _soktext, value);
    }

    private string _meddelande = string.Empty;

    public string Meddelande
    {
        get => _meddelande;
        private set => SetProperty(ref _meddelande, value);
    }

    private bool _arbetar;

    public bool Arbetar
    {
        get => _arbetar;
        private set
        {
            if (SetProperty(ref _arbetar, value))
            {
                OnPropertyChanged(nameof(KanValjaKundOchBokning));

                SparaCommand.NotifyCanExecuteChanged();
                SokCommand.NotifyCanExecuteChanged();
                HamtaLedigaCommand.NotifyCanExecuteChanged();
                BokaCommand.NotifyCanExecuteChanged();
                AvbrytAndringCommand.NotifyCanExecuteChanged();

                // PB-026
                AndraStatusCommand.NotifyCanExecuteChanged();

                // PB-024, PB-025 och PB-027
                LamnaUtCommand.NotifyCanExecuteChanged();
                AterlamnaCommand.NotifyCanExecuteChanged();
                UppdateraEkonomikommandon();
                UppdateraAterlamningskommandon();
            }
        }
    }

    #endregion

    #region Ladda sida
    public async Task LaddaAsync()
    {
        if (!KanHanteraUtrustning)
        {
            Meddelande =
                "Du saknar behörighet att hantera utrustning.";

            return;
        }

        if (Arbetar)
        {
            return;
        }


        Arbetar = true;
        Meddelande = string.Empty;

        try
        {
            if (RedigerarUtrustning)
            {
                int? enhetId = ValdEnhet?.UtrustningsenhetID;

                await UppdateraLedigaEnheterAsync();

                ValdEnhet = LedigaEnheter.FirstOrDefault(
                    e => e.UtrustningsenhetID == enhetId);

                await UppdateraListaAsync();
                return;
            }

            var typer = await _service.HamtaTyperAsync();

            ValdTyp = null;
            Typer.Clear();

            foreach (var typ in typer)
            {
                Typer.Add(typ);
            }

            ValdKategori = null;
            TomLedigaEnheter();
            Kategorier.Clear();

            var kategorier = Typer
                .Select(typ => typ.Kategori)
                .Where(kategori => !string.IsNullOrWhiteSpace(kategori))
                .Distinct()
                .OrderBy(kategori => kategori);

            foreach (var kategori in kategorier)
            {
                Kategorier.Add(kategori);
            }

            var kunder = await _service.HamtaKunderAsync();

            ValdKund = null;
            Kunder.Clear();

            foreach (var kund in kunder)
            {
                Kunder.Add(kund);
            }

            await UppdateraListaAsync();

            if (Typer.Count == 0)
            {
                Meddelande =
                    "Det saknas aktiva utrustningstyper. " +
                    "En utrustningstyp måste finnas innan exemplar registreras.";
            }
        }
        catch (Exception)
        {
            Meddelande =
                "Utrustningssidan kunde inte laddas. " +
                "Kontrollera anslutningen och öppna sidan igen.";
        }
        finally
        {
            Arbetar = false;
        }
    }

    #endregion

    #region Öppna befintlig utrustningspost

    public async Task OppnaForAndringAsync(
     int bokningId,
     int bokningsradId)
    {
        if (!KanHanteraUtrustning)
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet att ändra utrustningsbokningar.");
        }

        if (Arbetar)
        {
            throw new InvalidOperationException(
                "Utrustningssidan arbetar redan. Försök igen när den är klar.");
        }


        Arbetar = true;

        try
        {
            var post = await _service.HamtaUthyrningspostAsync(
                bokningId,
                bokningsradId);

            var typer = await _service.HamtaTyperAsync();
            var kunder = await _service.HamtaKunderAsync();

            var kund = kunder.FirstOrDefault(
                k => k.KundID == post.KundID);

            if (kund == null)
            {
                throw new InvalidOperationException(
                    "Bokningens aktiva kund kunde inte hämtas.");
            }

            var lediga = await _service.HamtaLedigaEnheterAsync(
                post.FranDatum,
                post.TillDatum,
                post.UthyrningID);

            await Bokningsval.LaddaForKundAsync(null);

            _redigeradPost = post;
            UppdateraRedigeringslage();

            ValdTyp = null;
            Typer.Clear();

            foreach (var typ in typer)
            {
                Typer.Add(typ);
            }

            Kategorier.Clear();

            var kategorier = typer
                .Select(t => t.Kategori)
                .Where(k => !string.IsNullOrWhiteSpace(k))
                .Distinct()
                .OrderBy(k => k);

            foreach (var kategori in kategorier)
            {
                Kategorier.Add(kategori);
            }

            if (!Kategorier.Contains(post.Kategori))
            {
                Kategorier.Add(post.Kategori);
            }

            ValdKund = null;
            Kunder.Clear();

            foreach (var k in kunder)
            {
                Kunder.Add(k);
            }

            ValdKund = kund;
            FranDatum = post.FranDatum;
            TillDatum = post.TillDatum;
            ValdKategori = post.Kategori;

            TomLedigaEnheter();

            foreach (var enhet in lediga.Where(e =>
                e.Utrustningstyp.Kategori == post.Kategori))
            {
                LedigaEnheter.Add(enhet);
            }

            ValdEnhet = LedigaEnheter.FirstOrDefault(
                e => e.UtrustningsenhetID == post.UtrustningsenhetID);

            Meddelande =
                $"Utrustningsposten på bokning {post.Bokningsnummer} är öppnad. " +
                "Ändra perioden eller välj ett annat ledigt exemplar.";
        }
        finally
        {
            Arbetar = false;
        }
    }

    private void AvslutaRedigering()
    {
        _redigeradPost = null;
        UppdateraRedigeringslage();

        ValdKund = null;
        Bokningsval.SkapaNyBokning = true;
        TomLedigaEnheter();
    }

    private void AvbrytAndring()
    {
        if (Arbetar)
            return;

        AvslutaRedigering();

        Meddelande =
            "Ändringsläget har stängts. Inga ytterligare ändringar har sparats.";
    }

    #endregion

    #region Sök i utrustningsregistret

    private async Task SokAsync()
    {
        Arbetar = true;
        Meddelande = string.Empty;

        try
        {
            await UppdateraListaAsync();

            Meddelande = Enheter.Count == 0
                ? "Ingen utrustning hittades."
                : $"{Enheter.Count} exemplar hittades.";
        }
        catch (Exception)
        {
            Meddelande = "Sökningen misslyckades. Försök igen.";
        }
        finally
        {
            Arbetar = false;
        }
    }

    private async Task UppdateraListaAsync()
    {
        var resultat = await _service.SokAsync(Soktext);

        Enheter.Clear();

        foreach (var enhet in resultat)
        {
            Enheter.Add(enhet);
        }
    }

    #endregion

    #region Registrera nytt exemplar

    private async Task SparaAsync()
    {
        Arbetar = true;
        Meddelande = string.Empty;

        try
        {
            if (ValdTyp is null)
            {
                Meddelande = "Välj en utrustningstyp.";
                return;
            }

            string sparatNummer = Inventarienummer.Trim();

            await _service.RegistreraAsync(
                ValdTyp.UtrustningstypID,
                Inventarienummer,
                LangdText,
                Storlek);

            Inventarienummer = string.Empty;
            LangdText = string.Empty;
            Storlek = string.Empty;

            Soktext = sparatNummer;

            try
            {
                await UppdateraListaAsync();

                Meddelande =
                    $"Utrustning {sparatNummer} har registrerats.";
            }
            catch (Exception)
            {
                Meddelande =
                    $"Utrustning {sparatNummer} har sparats, " +
                    "men listan kunde inte uppdateras. Tryck på Sök.";
            }
        }
        catch (ArgumentException ex)
        {
            Meddelande = ex.Message;
        }
        catch (InvalidOperationException ex)
        {
            Meddelande = ex.Message;
        }
        catch (Exception)
        {
            Meddelande =
                "Registreringen kunde inte bekräftas. " +
                "Sök på inventarienumret innan du försöker igen.";
        }
        finally
        {
            Arbetar = false;
        }
    }

    #endregion

    #region Hämta ledig utrustning

    private async Task HamtaLedigaAsync()
    {
        if (!ValideraBokningsUrval())
        {
            return;
        }

        Arbetar = true;
        Meddelande = string.Empty;
        TomLedigaEnheter();

        try
        {
            await UppdateraLedigaEnheterAsync();

            Meddelande = LedigaEnheter.Count == 0
                ? $"Ingen ledig utrustning i kategorin {ValdKategori} hittades för perioden."
                : $"{LedigaEnheter.Count} lediga exemplar i kategorin {ValdKategori} hittades.";
        }
        catch (Exception)
        {
            Meddelande = "Det gick inte att hämta ledig utrustning.";
        }
        finally
        {
            Arbetar = false;
        }
    }

    private async Task UppdateraLedigaEnheterAsync()
    {
        if (!FranDatum.HasValue ||
            !TillDatum.HasValue ||
            string.IsNullOrWhiteSpace(ValdKategori))
        {
            TomLedigaEnheter();
            return;
        }

        DateTime soktFranDatum = FranDatum.Value;
        DateTime soktTillDatum = TillDatum.Value;
        string soktKategori = ValdKategori!;
        int? exkluderadUthyrning = _redigeradPost?.UthyrningID;

        var lediga = await _service.HamtaLedigaEnheterAsync(
            soktFranDatum,
            soktTillDatum,
            exkluderadUthyrning);

        if (FranDatum != soktFranDatum ||
            TillDatum != soktTillDatum ||
            ValdKategori != soktKategori ||
            _redigeradPost?.UthyrningID != exkluderadUthyrning)
        {
            TomLedigaEnheter();
            return;
        }

        TomLedigaEnheter();

        foreach (var enhet in lediga.Where(enhet =>
            enhet.Utrustningstyp.Kategori == soktKategori))
        {
            LedigaEnheter.Add(enhet);
        }

        BokaCommand.NotifyCanExecuteChanged();
    }

    private void TomLedigaEnheter()
    {
        ValdEnhet = null;
        LedigaEnheter.Clear();
        BokaCommand.NotifyCanExecuteChanged();
    }

    private bool ValideraBokningsUrval()
    {
        if (string.IsNullOrWhiteSpace(ValdKategori))
        {
            Meddelande = "Välj en kategori.";
            return false;
        }

        if (!FranDatum.HasValue || !TillDatum.HasValue)
        {
            Meddelande = "Välj både startdatum och slutdatum.";
            return false;
        }

        if (FranDatum.Value.Date < DateTime.Today)
        {
            Meddelande =
                "Hyresperiodens startdatum får inte ligga före dagens datum.";
            return false;
        }

        if (FranDatum.Value >= TillDatum.Value)
        {
            Meddelande = "Slutdatum måste vara efter startdatum.";
            return false;
        }

        return true;
    }

    #endregion

    #region Boka utrustning

    private async Task BokaAsync()
    {
        if (Arbetar)
        {
            return;
        }

        if (!ValideraBokningsUrval())
        {
            return;
        }

        if (ValdKund is null)
        {
            Meddelande = "Välj en kund.";
            return;
        }

        var redigeradPost = _redigeradPost;

        if (redigeradPost == null && !Bokningsval.HarGiltigtVal)
        {
            Meddelande =
                "Välj en befintlig bokning eller markera Skapa en ny bokning.";
            return;
        }

        if (redigeradPost != null &&
            ValdKund.KundID != redigeradPost.KundID)
        {
            Meddelande =
                "Kunden får inte bytas när en befintlig utrustningspost ändras.";
            return;
        }

        if (ValdEnhet is null ||
            !LedigaEnheter.Contains(ValdEnhet))
        {
            Meddelande =
                "Sök ledig utrustning och välj en utrustningsenhet.";
            return;
        }

        var kund = ValdKund;
        var enhet = ValdEnhet;
        DateTime franDatum = FranDatum!.Value;
        DateTime tillDatum = TillDatum!.Value;

        int? befintligBokningId = Bokningsval.BefintligBokningId;

        Arbetar = true;
        Meddelande = redigeradPost == null
            ? "Bokningen sparas..."
            : "Ändringarna sparas...";

        try
        {
            (string Bokningsnummer, decimal Totalbelopp) resultat;

            if (redigeradPost != null)
            {
                resultat = await _service.UppdateraUthyrningsbokningAsync(
                    redigeradPost.BokningID,
                    redigeradPost.BokningsradID,
                    enhet.UtrustningsenhetID,
                    franDatum,
                    tillDatum,
                    redigeradPost.RowVersion);
            }
            else
            {
                resultat = await _service.SkapaUthyrningsbokningAsync(
                    kund.KundID,
                    enhet.UtrustningsenhetID,
                    franDatum,
                    tillDatum,
                    befintligBokningId);
            }

            string bekraftelse =
                (redigeradPost == null
                    ? $"Bokning {resultat.Bokningsnummer} är sparad.\n"
                    : $"Utrustningsposten på bokning {resultat.Bokningsnummer} är ändrad.\n") +
                $"Kund: {kund.Namn}\n" +
                $"Utrustning: {enhet.Utrustningstyp.Namn} " +
                $"({enhet.Inventarienummer})\n" +
                $"Period: {franDatum:yyyy-MM-dd} – {tillDatum:yyyy-MM-dd}\n" +
                "Status: RESERVERAD för vald period.\n" +
                $"Bokningens totala belopp efter eventuell rabatt: " +
                $"{resultat.Totalbelopp:N2} kr";

            if (redigeradPost != null)
            {
                AvslutaRedigering();
            }
            else
            {
                TomLedigaEnheter();
            }

            try
            {
                await UppdateraLedigaEnheterAsync();
                await UppdateraListaAsync();

                Meddelande = bekraftelse;
            }
            catch (Exception)
            {
                TomLedigaEnheter();

                Meddelande =
                    bekraftelse +
                    "\nListan kunde inte uppdateras. Sök ledig utrustning igen.";
            }
        }
        catch (ArgumentException ex)
        {
            TomLedigaEnheter();
            Meddelande = ex.Message;
        }
        catch (InvalidOperationException ex)
        {
            TomLedigaEnheter();
            Meddelande = ex.Message + " Sök ledig utrustning igen.";
        }
        catch (Exception ex)
        {
            TomLedigaEnheter();
            Meddelande =
                "Sparningen kunde inte bekräftas. " +
                "Kontrollera bokningsposten innan du försöker igen.\n" +
                ex.GetBaseException().Message;
        }
        finally
        {
            Arbetar = false;
        }
    }

    #endregion

    #region PB-026  Ändra utrustningsstatus

    private Utrustningsenhet? _valdStatusEnhet;

    public Utrustningsenhet? ValdStatusEnhet
    {
        get => _valdStatusEnhet;
        set
        {
            if (SetProperty(ref _valdStatusEnhet, value))
            {
                _ = LaddaUtlamningarAsync();
                UppdateraBokningsInfoText();
                OnPropertyChanged(nameof(ArSkoterSelected));
                AndraStatusCommand.NotifyCanExecuteChanged();
                LamnaUtCommand.NotifyCanExecuteChanged();
                AterlamnaCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _valdBokningsInfoText = string.Empty;

    public string ValdBokningsInfoText
    {
        get => _valdBokningsInfoText;
        private set => SetProperty(ref _valdBokningsInfoText, value);
    }

    private void UppdateraBokningsInfoText()
    {
        ValdBokningsInfoText = ValdUtlamning?.Visning ??
            (ValdStatusEnhet == null ? string.Empty : "Välj uthyrning nedan för korrekt bokningsinformation.");
    }

    private string? _nyUtrustningsstatus;

    public string? NyUtrustningsstatus
    {
        get => _nyUtrustningsstatus;
        set
        {
            if (SetProperty(ref _nyUtrustningsstatus, value))
            {
                AndraStatusCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private bool KanAndraStatus()
    {
        return !Arbetar &&
               ValdStatusEnhet != null &&
               (NyUtrustningsstatus == "TRASIG" ||
                NyUtrustningsstatus == "SERVICE" ||
                NyUtrustningsstatus == "TILLGANGLIG");
    }

    private async Task AndraStatusAsync()
    {
        if (!KanAndraStatus())
            return;

        int enhetId = ValdStatusEnhet!.UtrustningsenhetID;
        string inventarienummer = ValdStatusEnhet.Inventarienummer;
        string nyStatus = NyUtrustningsstatus!;

        Arbetar = true;
        Meddelande = string.Empty;

        try
        {
            await _service.AndraUtrustningsstatusAsync(
                enhetId, nyStatus);

            await UppdateraListaAsync();

            ValdStatusEnhet = Enheter.FirstOrDefault(
                e => e.UtrustningsenhetID == enhetId);

            NyUtrustningsstatus = null;

            await UppdateraLedigaEnheterAsync();

            Meddelande =
                $"Utrustning {inventarienummer} har markerats som {nyStatus}.";
        }
        catch (ArgumentException ex)
        {
            Meddelande = ex.Message;
        }
        catch (InvalidOperationException ex)
        {
            Meddelande = ex.Message;
        }
        catch (Exception)
        {
            Meddelande =
                "Det gick inte att bekräfta statusändringen. " +
                "Sök efter utrustningen innan du försöker igen.";
        }
        finally
        {
            Arbetar = false;
        }
    }

    #endregion

    #region PB-024, PB-025 , PB-027 Utlämning och Återlämning

    private bool KanLamnaUt()
    {
        return KanLamnaUtMedEkonomi();
    }

    private Task LamnaUtAsync()
    {
        return LamnaUtMedEkonomiAsync();
    }

    private bool KanAterlamna()
    {
        return KanRedigeraUtlamning && ValdStatusEnhet != null &&
            ValdUtlamning != null && Utlamningar.Contains(ValdUtlamning) &&
            ValdUtlamning.UtrustningsenhetID == ValdStatusEnhet.UtrustningsenhetID &&
            (ValdUtlamning.Kopplingsstatus == "UTLAMNAD" || ValdUtlamning.Kopplingsstatus == "UTHYRD");
    }

    private async Task AterlamnaAsync()
    {
        if (!KanAterlamna() || ValdStatusEnhet == null)
            return;

        int uthyrningId = ValdUtlamning!.UthyrningID;
        int enhetId = ValdStatusEnhet.UtrustningsenhetID;
        string nr = ValdStatusEnhet.Inventarienummer;

        Arbetar = true;
        Meddelande = string.Empty;

        try
        {
            // Återlämning (PB-025)
            await _service.AterlamnaUtrustningAsync(uthyrningId, enhetId);

            await UppdateraListaAsync();

            ValdStatusEnhet = Enheter.FirstOrDefault(e => e.UtrustningsenhetID == enhetId);
            await LaddaUtlamningarAsync();
            ValdUtlamning = Utlamningar.FirstOrDefault(u => u.UthyrningID == uthyrningId);
            Meddelande = $"Utrustning {nr} har återlämnats och är nu tillgänglig igen.";
        }
        catch (Exception ex)
        {
            Meddelande = ex.GetBaseException().Message;
        }
        finally
        {
            Arbetar = false;
        }
    }

    #endregion
}