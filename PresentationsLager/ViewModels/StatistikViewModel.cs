using AffarsLager;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Documents;
using PresentationsLager.Services;
using System.Globalization;
using AffärsLager.DTO;

namespace PresentationsLager.ViewModels;

public partial class StatistikViewModel : ObservableObject
{
    private readonly StatistikService _statistikService;
    private readonly InloggadAnvandare? _inloggadAnvandare;

    public bool KanVisaStatistik =>
        _inloggadAnvandare != null &&
        _inloggadAnvandare.AnvandareID > 0 &&
        BehorighetsRegler.HarBehorighet(
            _inloggadAnvandare.Roll, Behorighet.VisaStatistik);

    public bool KanHamtaStatistik => KanVisaStatistik && !Laddar;
    public bool KanExporteraRapport =>
        KanHamtaStatistik && RapportDokument != null;
    private readonly RapportService _rapportService;
    private static readonly CultureInfo SvenskKultur =
    CultureInfo.GetCultureInfo("sv-SE");

    public StatistikViewModel(
        StatistikService statistikService,
        InloggadAnvandare? anvandare = null)
    {
        _statistikService = statistikService;
        _inloggadAnvandare = anvandare;
        _rapportService = new RapportService();

        // Standarddatum – denna månad och motsvarande månad förra året
        FranDatum = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        TillDatum = FranDatum.AddMonths(1).AddDays(-1);

        JamforFranDatum = FranDatum.AddYears(-1);
        JamforTillDatum = TillDatum.AddYears(-1);

        Boendetyper = new ObservableCollection<BoendetypStatistikDTO>();
        BelaggningRader = new ObservableCollection<BelaggningRadDTO>();
        ForsaljningRader = new ObservableCollection<ForsaljningRadDTO>();
        UtrustningRader = new ObservableCollection<UtrustningRadDTO>();
        SkidskoleRader = new ObservableCollection<SkidskoleRadDTO>();

        Kategorier = new ObservableCollection<string> { "ALLA", "BOENDE", "UTRUSTNING", "SKIDSKOLA", "KONFERENS" };
        ValdKategori = "ALLA";

        _ = LaddaGrunddataOchStatistikAsync();
    }

    // Filter
    private DateTime _franDatum;
    public DateTime FranDatum { get => _franDatum; set => SetProperty(ref _franDatum, value); }

    private DateTime _tillDatum;
    public DateTime TillDatum { get => _tillDatum; set => SetProperty(ref _tillDatum, value); }

    private bool _jamforMedTidigarePeriod = true;
    public bool JamforMedTidigarePeriod { get => _jamforMedTidigarePeriod; set => SetProperty(ref _jamforMedTidigarePeriod, value); }

    private DateTime _jamforFranDatum;
    public DateTime JamforFranDatum { get => _jamforFranDatum; set => SetProperty(ref _jamforFranDatum, value); }

    private DateTime _jamforTillDatum;
    public DateTime JamforTillDatum { get => _jamforTillDatum; set => SetProperty(ref _jamforTillDatum, value); }

    private BoendetypStatistikDTO? _valdBodentyp;
    public BoendetypStatistikDTO? ValdBoendetyp { get => _valdBodentyp; set => SetProperty(ref _valdBodentyp, value); }

    private string _valdKategori = "ALLA";
    public string ValdKategori { get => _valdKategori; set => SetProperty(ref _valdKategori, value); }

    // Indikatorer PB-040
    private decimal _totalBelaggningProcent;
    public decimal TotalBelaggningProcent { get => _totalBelaggningProcent; private set => SetProperty(ref _totalBelaggningProcent, value); }

    private decimal _jamforBelaggningProcent;
    public decimal JamforBelaggningProcent { get => _jamforBelaggningProcent; private set => SetProperty(ref _jamforBelaggningProcent, value); }

    private string _belaggningSkillnadText = string.Empty;
    public string BelaggningSkillnadText { get => _belaggningSkillnadText; private set => SetProperty(ref _belaggningSkillnadText, value); }

    // Indikatorer PB-041
    private decimal _totalForsaljningKr;
    public decimal TotalForsaljningKr { get => _totalForsaljningKr; private set => SetProperty(ref _totalForsaljningKr, value); }

    private decimal _jamforForsaljningKr;
    public decimal JamforForsaljningKr { get => _jamforForsaljningKr; private set => SetProperty(ref _jamforForsaljningKr, value); }

    private string _forsaljningSkillnadText = string.Empty;
    public string ForsaljningSkillnadText { get => _forsaljningSkillnadText; private set => SetProperty(ref _forsaljningSkillnadText, value); }

    // Indikatorer PB-042
    private int _totalUtrustningAntal;
    public int TotalUtrustningAntal { get => _totalUtrustningAntal; private set => SetProperty(ref _totalUtrustningAntal, value); }

    private decimal _totalUtrustningIntakt;
    public decimal TotalUtrustningIntakt { get => _totalUtrustningIntakt; private set => SetProperty(ref _totalUtrustningIntakt, value); }

    // Indikatorer PB-043
    private int _totalSkidskoleDeltagare;
    public int TotalSkidskoleDeltagare { get => _totalSkidskoleDeltagare; private set => SetProperty(ref _totalSkidskoleDeltagare, value); }

    private decimal _totalSkidskoleIntakt;
    public decimal TotalSkidskoleIntakt { get => _totalSkidskoleIntakt; private set => SetProperty(ref _totalSkidskoleIntakt, value); }

    // UI & Laddning
    private bool _laddar;
    public bool Laddar
    {
        get => _laddar;
        private set
        {
            if (SetProperty(ref _laddar, value))
            {
                OnPropertyChanged(nameof(KanHamtaStatistik));
                OnPropertyChanged(nameof(KanExporteraRapport));
                HämtaStatistikCommand.NotifyCanExecuteChanged();
                ValjDennaManadCommand.NotifyCanExecuteChanged();
                ValjForraManadenCommand.NotifyCanExecuteChanged();
                ValjInnevarandeSasongCommand.NotifyCanExecuteChanged();
                ExporteraRapportPdfCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _statusMeddelande = string.Empty;
    public string StatusMeddelande { get => _statusMeddelande; private set => SetProperty(ref _statusMeddelande, value); }

    private FlowDocument? _rapportDokument;
    public FlowDocument? RapportDokument
    {
        get => _rapportDokument;
        private set
        {
            if (SetProperty(ref _rapportDokument, value))
            {
                OnPropertyChanged(nameof(KanExporteraRapport));
                ExporteraRapportPdfCommand.NotifyCanExecuteChanged();
            }
        }
    }

    // Samlingar
    public ObservableCollection<BoendetypStatistikDTO> Boendetyper { get; }
    public ObservableCollection<string> Kategorier { get; }
    public ObservableCollection<BelaggningRadDTO> BelaggningRader { get; }
    public ObservableCollection<ForsaljningRadDTO> ForsaljningRader { get; }
    public ObservableCollection<UtrustningRadDTO> UtrustningRader { get; }
    public ObservableCollection<SkidskoleRadDTO> SkidskoleRader { get; }

    [RelayCommand(CanExecute = nameof(KanHamtaStatistik))]
    private void ValjDennaManad()
    {
        if (!KanHamtaStatistik) return;

        FranDatum = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        TillDatum = FranDatum.AddMonths(1).AddDays(-1);
        JamforFranDatum = FranDatum.AddYears(-1);
        JamforTillDatum = TillDatum.AddYears(-1);
        _ = HämtaStatistikAsync();
    }

    [RelayCommand(CanExecute = nameof(KanHamtaStatistik))]
    private void ValjForraManaden()
    {
        if (!KanHamtaStatistik) return;

        var forraManad = DateTime.Today.AddMonths(-1);
        FranDatum = new DateTime(forraManad.Year, forraManad.Month, 1);
        TillDatum = FranDatum.AddMonths(1).AddDays(-1);
        JamforFranDatum = FranDatum.AddYears(-1);
        JamforTillDatum = TillDatum.AddYears(-1);
        _ = HämtaStatistikAsync();
    }

    [RelayCommand(CanExecute = nameof(KanHamtaStatistik))]
    private void ValjInnevarandeSasong()
    {
        if (!KanHamtaStatistik) return;

        int ar = DateTime.Today.Month >= 11 ? DateTime.Today.Year : DateTime.Today.Year - 1;
        FranDatum = new DateTime(ar, 11, 1);
        TillDatum = new DateTime(ar + 1, 4, 30);
        JamforFranDatum = FranDatum.AddYears(-1);
        JamforTillDatum = TillDatum.AddYears(-1);
        _ = HämtaStatistikAsync();
    }

    [RelayCommand(CanExecute = nameof(KanHamtaStatistik))]
    public async Task HämtaStatistikAsync()
    {
        if (!KanHamtaStatistik) return;

        try
        {
            Laddar = true;
            StatusMeddelande = "Beräknar statistik...";

            DateTime? jFran = JamforMedTidigarePeriod ? JamforFranDatum : null;
            DateTime? jTill = JamforMedTidigarePeriod ? JamforTillDatum : null;

            // PB-040 Logibeläggning
            var belres = await _statistikService.BeraknaBelaggningAsync(FranDatum, TillDatum, ValdBoendetyp?.BoendetypID, jFran, jTill);
            BelaggningRader.Clear();
            foreach (var r in belres.Rader) BelaggningRader.Add(r);
            TotalBelaggningProcent = belres.TotalBelaggningProcent;
            JamforBelaggningProcent = belres.JamforelseTotalBelaggningProcent;
            decimal belDiff = belres.SkillnadProcentEnheter;
            BelaggningSkillnadText = string.Format(SvenskKultur, "{0}{1:N1} %-enheter", belDiff >= 0 ? "+" : "", belDiff);

            // PB-041 Försäljningsstatistik
            var forres = await _statistikService.BeraknaForsaljningAsync(FranDatum, TillDatum, ValdKategori, jFran, jTill);
            ForsaljningRader.Clear();
            foreach (var r in forres.Rader) ForsaljningRader.Add(r);
            TotalForsaljningKr = forres.TotalForsaljningInklMoms;
            JamforForsaljningKr = forres.JamforelseTotalForsaljningInklMoms;
            decimal forDiff = forres.TotalDifferensKr;
            decimal forProc = forres.TotalForandringProcent;
            ForsaljningSkillnadText = string.Format(SvenskKultur, "{0}{1:N0} kr ({2}{3:N1} %)", forDiff >= 0 ? "+" : "", forDiff, forProc >= 0 ? "+" : "", forProc);

            // PB-042 Utrustningsstatistik
            var utres = await _statistikService.BeraknaUtrustningAsync(FranDatum, TillDatum, jFran, jTill);
            UtrustningRader.Clear();
            foreach (var r in utres.Rader) UtrustningRader.Add(r);
            TotalUtrustningAntal = utres.TotalAntalUthyrningar;
            TotalUtrustningIntakt = utres.TotalIntaktInklMoms;

            // PB-043 Skidskolestatistik
            var skires = await _statistikService.BeraknaSkidskolaAsync(FranDatum, TillDatum, jFran, jTill);
            SkidskoleRader.Clear();
            foreach (var r in skires.Rader) SkidskoleRader.Add(r);
            TotalSkidskoleDeltagare = skires.TotalAntalDeltagare;
            TotalSkidskoleIntakt = skires.TotalIntaktInklMoms;

            // PB-044 Ledningsrapport
            var rapportUnderlag = new LedningsrapportDTO
            {
                FranDatum = FranDatum,
                TillDatum = TillDatum,
                JamforFranDatum = jFran,
                JamforTillDatum = jTill,
                Belaggning = belres,
                Forsaljning = forres,
                Utrustning = utres,
                Skidskola = skires
            };

            RapportDokument = _rapportService.SkapaRapportDokument(rapportUnderlag);

            StatusMeddelande = $"Statistik uppdaterad {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            StatusMeddelande = $"Fel vid hämtning av statistik: {ex.Message}";
        }
        finally
        {
            Laddar = false;
        }
    }

    [RelayCommand(CanExecute = nameof(KanExporteraRapport))]
    private async Task ExporteraRapportPdfAsync()
    {
        if (!KanExporteraRapport) return;

        var dokument = RapportDokument!;
        Laddar = true;

        try
        {
            // Kontrollera aktuell databasroll även för en redan skapad rapport.
            await _statistikService.KontrolleraStatistikbehorighetAsync();

            bool lyckades = _rapportService.ExporteraRapportTillPdf(dokument);
            StatusMeddelande = lyckades
                ? "Rapporten exporterades / skrevs ut."
                : "Utskrift avbröts.";
        }
        catch (Exception ex)
        {
            StatusMeddelande = $"Rapporten kunde inte exporteras: {ex.Message}";
        }
        finally
        {
            Laddar = false;
        }
    }

    private async Task LaddaGrunddataOchStatistikAsync()
    {
        if (!KanVisaStatistik) return;

        try
        {
            var typar = await _statistikService.HamtaBoendetyperAsync();
            Boendetyper.Clear();
            Boendetyper.Add(new BoendetypStatistikDTO { BoendetypID = 0, Namn = "Alla stugtyper" });
            foreach (var b in typar) Boendetyper.Add(b);

            ValdBoendetyp = Boendetyper[0];

            await HämtaStatistikAsync();
        }
        catch (Exception ex)
        {
            StatusMeddelande = $"Initieringsfel: {ex.Message}";
        }
    }
}