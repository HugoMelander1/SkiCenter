
using AffarsLager;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed partial class BokningViewModel : ObservableObject
{
    private readonly BokningsService _bokningsService;
    private readonly InloggadAnvandare? _inloggadAnvandare;
    private readonly EmailService _emailService;

    public Task InitialLaddning { get; }

    // Konstruktor som tar emot en instans av BokningsService och initialiserar properties och kommandon.
    public BokningViewModel(
        BokningsService bokningsService,
        BokningsinnehallService bokningsinnehallService,
        EmailService emailService,
        InloggadAnvandare? anvandare = null)
    {
        _bokningsService = bokningsService;
        _bokningsinnehallService = bokningsinnehallService;
        _emailService = emailService;
        _inloggadAnvandare = anvandare;

        Kunder = new ObservableCollection<BokningKundDTO>();
        LedigaBoenden = new ObservableCollection<LedigtBoendeDTO>();
        Bokningar = new ObservableCollection<BokningLystDTO>();
        AllaBoenden = new ObservableCollection<LedigtBoendeDTO>();

        SökKunderCommand = new AsyncRelayCommand(LaddaKunderAsync, () => KanHanteraBoendebokningar);
        SökLedigaBoendenCommand =
            new AsyncRelayCommand(() => LaddaLedigaBoendenAsync(), () => KanHanteraBoendebokningar);
        SkapaBokningCommand = new AsyncRelayCommand(SparaBokningAsync, () => KanHanteraBoendebokningar);

        LaddaBokningFörOmbokningCommand =
            new AsyncRelayCommand(LaddaBokningFörOmbokningAsync, () => KanHanteraBoendebokningar);
        AvbokaCommand = new AsyncRelayCommand(AvbokaBokningAsync, () => KanHanteraBoendebokningar);
        AvbrytRedigeringCommand = new RelayCommand(RensaFormulär);

        KontrolleraÖnskatBoendeCommand =
            new AsyncRelayCommand(KontrolleraÖnskatBoendeAsync, () => KanHanteraBoendebokningar);
        AvbokaValdPostCommand = new AsyncRelayCommand(
            AvbokaValdPostAsync,
            KanAvbokaValdPost);

        AndraUtrustningspostCommand = new AsyncRelayCommand(
            AndraUtrustningspostAsync,
            KanAndraUtrustningspost);

        AndraSkidskolepostCommand = new AsyncRelayCommand(
            AndraSkidskolepostAsync,
            KanAndraSkidskolepost);

        InitialLaddning = Task.WhenAll(
            LaddaKunderAsync(),
            LaddaBokningarAsync(),
            LaddaLedigaBoendenAsync(),
            LaddaAllaBoendenAsync());
    }

    // Variabel för att hålla reda på om vi är i redigeringsläge (ombokning) och vilken bokning som redigeras
    private int? _redigerarBokningId;
    public bool ÄrIRedigeringsLäge => _redigerarBokningId.HasValue;

    // Property för att låsa kundvalet i gränssnittet vid redigering
    public bool KanVäljaKund => KanHanteraBoendebokningar && !_redigerarBokningId.HasValue;

    // Variabler för att spara ursprungligt pris och visa prisskillnad
    private decimal _ursprungligtTotalBelopp = 0m;

    // PB-013: Övriga aktiva tjänster behålls när boendets pris räknas om.
    private decimal _ovrigaTjansterBelopp = 0m;

    private string _prisSkillnadText = string.Empty;
    public string PrisSkillnadText
    {
        get => _prisSkillnadText;
        private set => SetProperty(ref _prisSkillnadText, value);
    }

    private string _skapaKnappText = "Bekräfta & Skapa Bokning";
    public string SkapaKnappText
    {
        get => _skapaKnappText;
        set => SetProperty(ref _skapaKnappText, value);
    }

    // Datum
    private DateTime _frånDatum = DateTime.Today.AddDays(1);
    public DateTime FranDatum
    {
        get => _frånDatum;
        set
        {
            if (SetProperty(ref _frånDatum, value))
            {
                if (TillDatum <= FranDatum)
                    TillDatum = FranDatum.AddDays(1);

                _ = LaddaLedigaBoendenAsync();
                BeräknaPris();
            }
        }
    }

    private DateTime _tillDatum = DateTime.Today.AddDays(8);
    public DateTime TillDatum
    {
        get => _tillDatum;
        set
        {
            if (SetProperty(ref _tillDatum, value))
            {
                _ = LaddaLedigaBoendenAsync();
                BeräknaPris();
            }
        }
    }

    // Kundväljare
    private string _kundSökord = string.Empty;
    public string KundSökord
    {
        get => _kundSökord;
        set => SetProperty(ref _kundSökord, value);
    }

    private BokningKundDTO? _valdkund;
    public BokningKundDTO? ValdKund
    {
        get => _valdkund;
        set
        {
            if (SetProperty(ref _valdkund, value))
            {
                BeräknaPris();
            }
        }
    }

    // Boendeväljare
    private LedigtBoendeDTO? _valtBoende;
    public LedigtBoendeDTO? ValtBoende
    {
        get => _valtBoende;
        set
        {
            if (SetProperty(ref _valtBoende, value))
            {
                BeräknaPris();
            }
        }
    }

    // Vald bokning i översikten längst ner
    // Vald bokning i översikten längst ner
    private BokningLystDTO? _valdBokningIÖversikt;

    public BokningLystDTO? ValdBokningIÖversikt
    {
        get => _valdBokningIÖversikt;
        set
        {
            if (SetProperty(ref _valdBokningIÖversikt, value))
            {
                // Bekräftelsen gäller endast den tidigare markerade bokningen.
                BekraftarHelavbokning = false;

                _ = LaddaBokningsposterAsync();
            }
        }
    }

    // Tillval & Pris
    private bool _avbeställningsskydd = false;
    public bool Avbeställningsskydd
    {
        get => _avbeställningsskydd;
        set
        {
            if (SetProperty(ref _avbeställningsskydd, value))
            {
                BeräknaPris();
            }
        }
    }

    // Beräknat totalpris
    private decimal _beräknatTotalPris = 0m;
    public decimal BeräknatTotalPris
    {
        get => _beräknatTotalPris;
        private set => SetProperty(ref _beräknatTotalPris, value);
    }

    // Prisspecifikation
    private string _prisSpecifikation = string.Empty;
    public string PrisSpecifikation
    {
        get => _prisSpecifikation;
        private set => SetProperty(ref _prisSpecifikation, value);
    }

    // Statusmeddelande
    private string _statusMeddelande = string.Empty;
    public string StatusMeddelande
    {
        get => _statusMeddelande;
        set => SetProperty(ref _statusMeddelande, value);
    }

    // Antal gäster
    private int _antalGäster = 2;
    public int AntalGäster
    {
        get => _antalGäster;
        set => SetProperty(ref _antalGäster, value);
    }

    // Kommentar
    private string _kommentar = string.Empty;
    public string Kommentar
    {
        get => _kommentar;
        set => SetProperty(ref _kommentar, value);
    }


    // Samlingar och kommandon
    public ObservableCollection<BokningKundDTO> Kunder { get; }
    public ObservableCollection<LedigtBoendeDTO> LedigaBoenden { get; }
    public ObservableCollection<BokningLystDTO> Bokningar { get; }

    public IAsyncRelayCommand SökKunderCommand { get; }
    public IAsyncRelayCommand SökLedigaBoendenCommand { get; }
    public IAsyncRelayCommand SkapaBokningCommand { get; }

    public IAsyncRelayCommand LaddaBokningFörOmbokningCommand { get; }
    public IAsyncRelayCommand AvbokaCommand { get; }
    public IRelayCommand AvbrytRedigeringCommand { get; }

    // Metoder för att ladda kunder, lediga boenden och bokningar samt beräkna pris och skapa bokning
    private async Task LaddaKunderAsync()
    {
        if (!KanHanteraBoendebokningar) return;

        try
        {
            var lista = await _bokningsService.HämtaKunderAsync(KundSökord);

            Kunder.Clear();

            foreach (var k in lista)
                Kunder.Add(k);
        }
        catch (Exception ex)
        {
            StatusMeddelande =
                $"Fel vid hämtning av kunder: {ex.InnerException?.Message ?? ex.Message}";
        }
    }

    // LaddaLedigaBoendenAsync tar emot förvalt boendeID så att markerat boende inte försvinner
    private async Task LaddaLedigaBoendenAsync(
        int? förvaltBoendeenhetId = null)
    {
        if (!KanHanteraBoendebokningar) return;

        try
        {
            int? nuvarandeBoendeId =
                förvaltBoendeenhetId ?? ValtBoende?.BoendeenhetID;

            var lista = await _bokningsService.HämtaLedigaBoendenAsync(
                FranDatum,
                TillDatum,
                _redigerarBokningId);

            LedigaBoenden.Clear();

            foreach (var b in lista)
                LedigaBoenden.Add(b);

            // Markerar det bokat/valda boendet i lista 3
            if (nuvarandeBoendeId.HasValue)
            {
                ValtBoende = LedigaBoenden.FirstOrDefault(
                    b => b.BoendeenhetID == nuvarandeBoendeId.Value);
            }
            else
            {
                ValtBoende = null;
            }
        }
        catch (Exception ex)
        {
            StatusMeddelande =
                $"Fel vid hämtning av boenden: {ex.InnerException?.Message ?? ex.Message}";
        }
    }

    // Metod för att ladda befintliga bokningar
    private async Task LaddaBokningarAsync()
    {
        if (!KanLasaBokningar) return;

        try
        {
            var lista = await _bokningsService.HämtaBokningarAsync();

            // Behåll vald bokning, men ersätt den med aktuella databasuppgifter.
            int? valdBokningId = ValdBokningIÖversikt?.BokningID;

            ValdBokningIÖversikt = null;
            Bokningar.Clear();

            foreach (var bokning in lista)
            {
                Bokningar.Add(bokning);
            }

            ValdBokningIÖversikt = Bokningar.FirstOrDefault(
                b => b.BokningID == valdBokningId);

            // PB-021: Uppdatera receptionens sökresultat
            // samt dagens planerade in- och utcheckningar.
            UppdateraReceptionListor();
            await UppdateraUtcheckadeRumAsync();
        }
        catch (Exception ex)
        {
            StatusMeddelande =
                $"Fel vid hämtning av bokningar: {ex.InnerException?.Message ?? ex.Message}";
        }
    }

    // Används när personalen öppnar bokningshanteringen igen.
    public Task UppdateraOversiktAsync()
    {
        return LaddaBokningarAsync();
    }

    // Beräknar pris OCH prisskillnad vid redigering
    private void BeräknaPris()
    {
        if (ValtBoende == null)
        {
            BeräknatTotalPris = 0m;
            PrisSpecifikation =
                "Välj ett boende i listan för att se prisspecifikation.";
            PrisSkillnadText = string.Empty;
            return;
        }

        int nätter = (TillDatum - FranDatum).Days;

        if (nätter <= 0)
        {
            BeräknatTotalPris = 0m;
            PrisSpecifikation = "Slutdatum måste vara efter startdatum.";
            PrisSkillnadText = string.Empty;
            return;
        }

        decimal dygnspris = ValtBoende.Dygnspris;
        decimal brutto = dygnspris * nätter;
        decimal rabattProcent = ValdKund?.RabattProcent ?? 0m;

        decimal rabattKr = decimal.Round(
            brutto * rabattProcent / 100m,
            2,
            MidpointRounding.AwayFromZero);

        decimal boendeBelopp = brutto - rabattKr;
        decimal tillval = Avbeställningsskydd ? 300m : 0m;

        decimal ovrigaTjanster = ÄrIRedigeringsLäge
            ? _ovrigaTjansterBelopp
            : 0m;

        BeräknatTotalPris =
            boendeBelopp + ovrigaTjanster + tillval;

        PrisSpecifikation =
            $"Boende: {nätter} nätter x {dygnspris:N2} kr = {brutto:N2} kr.\n" +
            $"Boenderabatt: {rabattProcent:0.##}% (-{rabattKr:N2} kr).\n" +
            $"Boende efter rabatt: {boendeBelopp:N2} kr.\n" +
            $"Övriga aktiva tjänster: {ovrigaTjanster:N2} kr.\n" +
            $"Avbeställningsskydd: {tillval:N2} kr.";

        // Beräkna prisskillnad vid redigering
        if (ÄrIRedigeringsLäge)
        {
            decimal skillnad =
                BeräknatTotalPris - _ursprungligtTotalBelopp;

            if (skillnad > 0)
                PrisSkillnadText = $"Prisskillnad: +{skillnad:N2} kr";
            else if (skillnad < 0)
                PrisSkillnadText = $"Prisskillnad: {skillnad:N2} kr";
            else
                PrisSkillnadText = "Prisskillnad: 0,00 kr";
        }
        else
        {
            PrisSkillnadText = string.Empty;
        }
    }

    // Sparar ursprungligt totalbelopp vid ombokning
    private async Task LaddaBokningFörOmbokningAsync()
    {
        if (!KanHanteraBoendebokningar) return;
        var bokning = ValdBokningIÖversikt;

        if (bokning == null)
        {
            StatusMeddelande = "Markera en bokning i översikten att ändra.";
            return;
        }

        if (bokning.Status != "UTKAST" &&
            bokning.Status != "PRELIMINAR" &&
            bokning.Status != "BEKRAFTAD")
        {
            StatusMeddelande =
                "Boendet kan inte ombokas i bokningens nuvarande status.";
            return;
        }

        if (bokning.BoendeenhetID <= 0 ||
            !bokning.FranDatum.HasValue ||
            !bokning.TillDatum.HasValue)
        {
            StatusMeddelande =
                "Denna bokning saknar boende. " +
                "Boendeformuläret kan inte ändra utrustning eller skidskola.";
            return;
        }

        try
        {
            // PB-013: Läs aktuella poster innan redigeringsläget öppnas.
            var poster = await _bokningsinnehallService.HamtaPosterAsync(
                bokning.BokningID);

            if (ValdBokningIÖversikt?.BokningID != bokning.BokningID)
                return;

            var boenderader = poster
                .Where(p => p.Radtyp == "BOENDE" && p.Status == "AKTIV")
                .ToList();

            if (boenderader.Count != 1)
            {
                StatusMeddelande =
                    "Boendeformuläret kräver exakt en aktiv boendepost.";
                return;
            }

            int boenderadId = boenderader.Single().BokningsradID;

            decimal ovrigaTjanster = poster
                .Where(p =>
                    p.Status == "AKTIV" &&
                    p.BokningsradID != boenderadId)
                .Sum(p => p.Belopp);

            // Rensa eventuell sökning så att alla kunder finns tillgängliga i samlingen
            if (!string.IsNullOrWhiteSpace(KundSökord))
            {
                KundSökord = string.Empty;
            }

            await LaddaKunderAsync();

            if (ValdBokningIÖversikt?.BokningID != bokning.BokningID)
                return;

            var kund = Kunder.FirstOrDefault(
                k => k.KundID == bokning.KundID);

            if (kund == null)
            {
                StatusMeddelande =
                    "Bokningens kund kunde inte hämtas. Ingen ombokning har öppnats.";
                return;
            }

            _redigerarBokningId = bokning.BokningID;
            _ursprungligtTotalBelopp = bokning.Totalbelopp;
            _ovrigaTjansterBelopp = ovrigaTjanster;

            SkapaKnappText = "Spara Ändringar";
            OnPropertyChanged(nameof(ÄrIRedigeringsLäge));
            OnPropertyChanged(nameof(KanVäljaKund));

            // Välj kunden i listan
            ValdKund = kund;

            // Sätt datum och tillval
            _frånDatum = bokning.FranDatum.Value;
            _tillDatum = bokning.TillDatum.Value;
            OnPropertyChanged(nameof(FranDatum));
            OnPropertyChanged(nameof(TillDatum));

            Avbeställningsskydd = bokning.Avbestallningsskydd;
            Kommentar = bokning.Kommentar;

            // Ladda boenden för perioden och markera det bokade boendet
            await LaddaLedigaBoendenAsync(bokning.BoendeenhetID);

            BeräknaPris();

            StatusMeddelande =
                $"Bokning {bokning.Bokningsnummer}. " +
                "Ändringarna gäller boendet. " +
                "Utrustningens och skidskolans datum är oförändrade.";
        }
        catch (Exception)
        {
            StatusMeddelande =
                "Bokningens innehåll kunde inte hämtas. " +
                "Uppdatera översikten och försök igen.";
        }
    }

    // Avbokar den valda bokningen i översikten
    // Avbokar den valda bokningen i översikten
    private Task AvbokaBokningAsync()
    {
        return AvbokaHelaBokningenAsync();
    }

    // Rensar formuläret och återställer alla properties till standardvärden
    private void RensaFormulär()
    {
        _redigerarBokningId = null;
        _ursprungligtTotalBelopp = 0m;
        _ovrigaTjansterBelopp = 0m;

        PrisSkillnadText = string.Empty;
        SkapaKnappText = "Bekräfta & Skapa Bokning";

        OnPropertyChanged(nameof(ÄrIRedigeringsLäge));
        OnPropertyChanged(nameof(KanVäljaKund));

        ValdKund = null;
        ValtBoende = null;
        Avbeställningsskydd = false;
        FranDatum = DateTime.Today.AddDays(1);
        TillDatum = DateTime.Today.AddDays(8);
        StatusMeddelande = string.Empty;
        Kommentar = string.Empty;
    }

    // Metod för att skapa eller spara ombokning baserat på valda parametrar
    private async Task SparaBokningAsync()
    {
        if (!KanHanteraBoendebokningar) return;
        try
        {
            StatusMeddelande = string.Empty;

            if (ValdKund == null)
            {
                StatusMeddelande = "Vänligen välj en kund i listan.";
                return;
            }

            if (ValtBoende == null)
            {
                StatusMeddelande =
                    "Vänligen välj ett ledigt boende i listan.";
                return;
            }

            if (ÄrIRedigeringsLäge && _redigerarBokningId.HasValue)
            {
                // Uppdatera/Omboka befintlig bokning
                var resOmboka = await _bokningsService.UppdateraBokningAsync(
                    _redigerarBokningId.Value,
                    ValdKund.KundID,
                    ValtBoende.BoendeenhetID,
                    FranDatum,
                    TillDatum,
                    Avbeställningsskydd,
                    AntalGäster,
                    Kommentar);

                if (resOmboka.Lyckades)
                {
                    RensaFormulär();
                    await LaddaLedigaBoendenAsync();
                    await LaddaBokningarAsync();
                }

                StatusMeddelande = resOmboka.Meddelande;
            }
            else
            {
                // Skapa helt ny bokning
                var res = await _bokningsService.SkapaBokningAsync(
                    ValdKund.KundID,
                    ValtBoende.BoendeenhetID,
                    FranDatum,
                    TillDatum,
                    Avbeställningsskydd,
                    AntalGäster,
                    Kommentar);

                if (res.Lyckades)
                {
                    RensaFormulär();
                    await LaddaLedigaBoendenAsync();
                    await LaddaBokningarAsync();
                }

                StatusMeddelande = res.Meddelande;
            }
        }
        catch (Exception ex)
        {
            StatusMeddelande =
                $"Fel vid sparande av bokning: {ex.InnerException?.Message ?? ex.Message}";
        }
    }

    // Samling för alla boenden  önskat boende i ruta 2
    public ObservableCollection<LedigtBoendeDTO> AllaBoenden { get; }
        = new();

    private LedigtBoendeDTO? _önskaBoende;
    public LedigtBoendeDTO? ValtÖnskatBoende
    {
        get => _önskaBoende;
        set => SetProperty(ref _önskaBoende, value);
    }

    private bool _visaStatusRuta;
    public bool VisaStatusRuta
    {
        get => _visaStatusRuta;
        set => SetProperty(ref _visaStatusRuta, value);
    }

    private bool _arÖnskatBoendeLedigt;
    public bool ArÖnskatBoendeLedigt
    {
        get => _arÖnskatBoendeLedigt;
        set => SetProperty(ref _arÖnskatBoendeLedigt, value);
    }

    private string _statusRutaText = string.Empty;
    public string StatusRutaText
    {
        get => _statusRutaText;
        set => SetProperty(ref _statusRutaText, value);
    }

    // Kommando för att kontrollera om det önskade boendet är ledigt
    public IAsyncRelayCommand KontrolleraÖnskatBoendeCommand { get; }

    // Ladda alla boenden för att kunna välja ett önskat boende
    private async Task LaddaAllaBoendenAsync()
    {
        if (!KanHanteraBoendebokningar) return;

        try
        {
            var lista = await _bokningsService.HämtaAllaBoendenAsync();

            AllaBoenden.Clear();

            foreach (var b in lista)
                AllaBoenden.Add(b);
        }
        catch (Exception ex)
        {
            StatusMeddelande =
                $"Fel vid hämtning av boendelista: {ex.Message}";
        }
    }

    public async Task KontrolleraÖnskatBoendeAsync()
    {
        if (!KanHanteraBoendebokningar) return;

        if (ValtÖnskatBoende == null)
        {
            StatusMeddelande =
                "Välj ett önskat boende i listan först.";
            return;
        }

        var (arLedigt, enhetskod) =
            await _bokningsService.KontrolleraBoendeTillganglighetAsync(
                ValtÖnskatBoende.BoendeenhetID,
                FranDatum,
                TillDatum);

        ArÖnskatBoendeLedigt = arLedigt;
        VisaStatusRuta = true;

        if (arLedigt)
        {
            StatusRutaText =
                $" Önskat boende ({enhetskod}) är LEDIGT under valda datum!";

            // Markera boendet automatiskt i den vanliga lediglistan 
            ValtBoende = LedigaBoenden.FirstOrDefault(
                b => b.BoendeenhetID == ValtÖnskatBoende.BoendeenhetID);
        }
        else
        {
            StatusRutaText =
                $" Önskat boende ({enhetskod}) är UPPTAGET under vald period. Se lediga alternativ i del 3 !";

            ValtBoende = null;
        }
    }



    // PB-020  Skicka om bekräftelse via e-post
    [RelayCommand(CanExecute = nameof(KanHanteraBekraftelser))]
    private async Task SkickaOmBekraftelseAsync()
    {
        if (!KanHanteraBekraftelser) return;
        if (ValdBokningIÖversikt == null)
        {
            StatusMeddelande = "Välj en bokning i översikten först."; // Validering 
            return;
        }



        var (lyckades, meddelande) = await _emailService.SkickaOmBekraftelseAsync(ValdBokningIÖversikt.Bokningsnummer);
        StatusMeddelande = meddelande;
    }
}
