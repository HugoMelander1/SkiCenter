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

public sealed class PrivatlektionViewModel : ObservableObject
{
    private readonly PrivatlektionsService _service;
    private readonly InloggadAnvandare? _anvandare;

    public bool KanHanteraSkidskola =>
        _anvandare != null &&
        _anvandare.AnvandareID > 0 &&
        BehorighetsRegler.HarBehorighet(
            _anvandare.Roll,
            Behorighet.HanteraSkidskola);

    private int _listLaddningId;

    // PB-013: Samma bokningsväljare som för gruppskidskola och utrustning.
    public BokningsvalViewModel Bokningsval { get; }

    private PrivatlektionsAndringDTO? _andringsunderlag;

    public bool AndrarPrivatlektion => _andringsunderlag != null;

    public bool KanValjaKundOchDeltagare =>
        KanHanteraSkidskola && !Arbetar && !AndrarPrivatlektion;

    public string BokaKnappText => AndrarPrivatlektion
        ? "Spara ändringar"
        : "Boka privatlektion";

    public string AndringsText => _andringsunderlag == null
        ? string.Empty
        : $"Bokning {_andringsunderlag.Bokningsnummer}\n" +
          $"Deltagare: {string.Join(", ", _andringsunderlag.Deltagarnamn)}\n" +
          $"Nuvarande lektion: " +
          $"{_andringsunderlag.StartDatumTid:yyyy-MM-dd HH:mm} - " +
          $"{_andringsunderlag.SlutDatumTid:HH:mm}\n" +
          $"Nuvarande lektionsbelopp: " +
          $"{_andringsunderlag.Lektionsbelopp:N2} kr";

    public PrivatlektionViewModel(
        PrivatlektionsService service,
        BokningsinnehallService bokningsinnehallService,
        InloggadAnvandare? anvandare = null)
    {
        _service = service;
        _anvandare = anvandare;

        Bokningsval = new BokningsvalViewModel(
            bokningsinnehallService);

        BokaPrivatlektionCommand = new AsyncRelayCommand(
            BokaAsync,
            KanBoka);

        SokKunderCommand = new AsyncRelayCommand(
            SokKunderAsync,
            () => KanValjaKundOchDeltagare);

        UppdateraCommand = new AsyncRelayCommand(
            LaddaAsync,
            () => KanHanteraSkidskola && !Arbetar);

        UppdateraDeltagarlistaCommand = new AsyncRelayCommand(
            LaddaAsync,
            () => KanHanteraSkidskola && !Arbetar &&
                HarValtTillfalle &&
                !LaddarDeltagarlista);

        AvbrytAndringCommand = new RelayCommand(
            AvbrytAndring,
            () => KanHanteraSkidskola && !Arbetar && AndrarPrivatlektion);

        Bokningsval.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName ==
                nameof(BokningsvalViewModel.HarGiltigtVal))
            {
                BokaPrivatlektionCommand.NotifyCanExecuteChanged();
            }
        };

        _ = LaddaAsync();
    }

    public IReadOnlyList<string> PassAlternativ { get; } =
        new[] { "FM", "EM" };

    public ObservableCollection<SkidlarareDTO> Larare { get; } = new();

    public ObservableCollection<KundDTO> Kunder { get; } = new();

    public ObservableCollection<SkidskoletillfalleDTO> Tillfallen { get; }
        = new();

    public ObservableCollection<SkidskoleDeltagareDTO> Deltagarlista { get; }
        = new();

    private DateTime? _valtDatum = NastaVardag();
    public DateTime? ValtDatum
    {
        get => _valtDatum;
        set
        {
            if (SetProperty(ref _valtDatum, value))
            {
                BokaPrivatlektionCommand.NotifyCanExecuteChanged();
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
                BokaPrivatlektionCommand.NotifyCanExecuteChanged();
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
                BokaPrivatlektionCommand.NotifyCanExecuteChanged();
            }
        }
    }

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
                // Kundbyte rensar tidigare bokningsval.
                _ = Bokningsval.LaddaForKundAsync(
                    AndrarPrivatlektion ? null : value?.KundID);

                BokaPrivatlektionCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private bool _tvaDeltagare;
    public bool TvaDeltagare
    {
        get => _tvaDeltagare;
        set
        {
            if (SetProperty(ref _tvaDeltagare, value))
            {
                OnPropertyChanged(nameof(AntalDeltagare));
                BokaPrivatlektionCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public int AntalDeltagare =>
        _andringsunderlag?.AntalDeltagare ??
        (TvaDeltagare ? 2 : 1);

    private string _fornamn1 = string.Empty;
    public string Fornamn1
    {
        get => _fornamn1;
        set
        {
            if (SetProperty(ref _fornamn1, value))
            {
                BokaPrivatlektionCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _efternamn1 = string.Empty;
    public string Efternamn1
    {
        get => _efternamn1;
        set
        {
            if (SetProperty(ref _efternamn1, value))
            {
                BokaPrivatlektionCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private DateTime? _fodelsedatum1;
    public DateTime? Fodelsedatum1
    {
        get => _fodelsedatum1;
        set => SetProperty(ref _fodelsedatum1, value);
    }

    private string _fornamn2 = string.Empty;
    public string Fornamn2
    {
        get => _fornamn2;
        set
        {
            if (SetProperty(ref _fornamn2, value))
            {
                BokaPrivatlektionCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _efternamn2 = string.Empty;
    public string Efternamn2
    {
        get => _efternamn2;
        set
        {
            if (SetProperty(ref _efternamn2, value))
            {
                BokaPrivatlektionCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private DateTime? _fodelsedatum2;
    public DateTime? Fodelsedatum2
    {
        get => _fodelsedatum2;
        set => SetProperty(ref _fodelsedatum2, value);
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

                UppdateraDeltagarlistaCommand.NotifyCanExecuteChanged();

                _ = LaddaDeltagarlistaAsync();
            }
        }
    }

    public bool HarValtTillfalle => ValtTillfalle != null;

    public string ValtTillfalleText => ValtTillfalle == null
        ? "Inget tillfälle valt."
        : $"Privatlektion {ValtTillfalle.StartDatumTid:yyyy-MM-dd}, " +
          $"{ValtTillfalle.Pass}";

    private string _statusMeddelande = string.Empty;
    public string StatusMeddelande
    {
        get => _statusMeddelande;
        private set => SetProperty(ref _statusMeddelande, value);
    }

    private bool _harFel;
    public bool HarFel
    {
        get => _harFel;
        private set => SetProperty(ref _harFel, value);
    }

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

    private bool _arbetar;
    public bool Arbetar
    {
        get => _arbetar;
        private set
        {
            if (SetProperty(ref _arbetar, value))
            {
                OnPropertyChanged(nameof(KanAnvandaFormular));
                UppdateraAndringslage();

                UppdateraCommand.NotifyCanExecuteChanged();
                UppdateraDeltagarlistaCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool KanAnvandaFormular => KanHanteraSkidskola && !Arbetar;

    public IAsyncRelayCommand BokaPrivatlektionCommand { get; }

    public IAsyncRelayCommand SokKunderCommand { get; }

    public IAsyncRelayCommand UppdateraCommand { get; }

    public IAsyncRelayCommand UppdateraDeltagarlistaCommand { get; }

    public IRelayCommand AvbrytAndringCommand { get; }

    private void VisaStatus(string meddelande, bool harFel = false)
    {
        HarFel = harFel;
        StatusMeddelande = meddelande;
    }

    private void UppdateraAndringslage()
    {
        OnPropertyChanged(nameof(AndrarPrivatlektion));
        OnPropertyChanged(nameof(KanValjaKundOchDeltagare));
        OnPropertyChanged(nameof(BokaKnappText));
        OnPropertyChanged(nameof(AndringsText));
        OnPropertyChanged(nameof(AntalDeltagare));

        BokaPrivatlektionCommand.NotifyCanExecuteChanged();
        SokKunderCommand.NotifyCanExecuteChanged();
        AvbrytAndringCommand.NotifyCanExecuteChanged();
    }

    private bool KanBoka()
    {
        if (!KanHanteraSkidskola || Arbetar ||
            _anvandare == null ||
            _anvandare.AnvandareID <= 0 ||
            !ValtDatum.HasValue ||
            !PassAlternativ.Contains(ValtPass) ||
            ValdLarare == null)
        {
            return false;
        }

        if (AndrarPrivatlektion)
        {
            return true;
        }

        return ValdKund != null &&
            Bokningsval.HarGiltigtVal &&
            !string.IsNullOrWhiteSpace(Fornamn1) &&
            !string.IsNullOrWhiteSpace(Efternamn1) &&
            (!TvaDeltagare ||
                (!string.IsNullOrWhiteSpace(Fornamn2) &&
                 !string.IsNullOrWhiteSpace(Efternamn2)));
    }

    #region Ändra befintlig privatlektion

    // Navigeringen öppnar hela lektionen från en av dess aktiva poster.
    public async Task OppnaForAndringAsync(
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
                "Privatlektionssidan arbetar redan. Försök igen när den är klar.");
        }

        Arbetar = true;

        try
        {
            // Läs allt innan ett tidigare formulär ersätts.
            var underlag = await _service.HamtaAndringsunderlagAsync(
                bokningId,
                bokningsradId);

            var larare = await _service.HamtaAktivaLarareAsync();

            DateTime? filter = VisaAllaDatum
                ? null
                : underlag.StartDatumTid.Date;

            var tillfallen = await _service.HamtaPrivattillfallenAsync(
                filter);

            await Bokningsval.LaddaForKundAsync(null);

            _andringsunderlag = underlag;
            UppdateraAndringslage();

            ValdKund = null;
            RensaDeltagaruppgifter();

            ValtDatum = underlag.StartDatumTid.Date;
            ValtPass = underlag.Pass;

            ValdLarare = null;
            Larare.Clear();

            foreach (var lararePost in larare)
            {
                Larare.Add(lararePost);
            }

            ValdLarare = Larare.FirstOrDefault(
                l => l.SkidlarareID == underlag.SkidlarareID);

            ValtTillfalle = null;
            Tillfallen.Clear();

            foreach (var tillfalle in tillfallen)
            {
                Tillfallen.Add(tillfalle);
            }

            ValtTillfalle = Tillfallen.FirstOrDefault(t =>
                t.SkidskoletillfalleID ==
                    underlag.SkidskoletillfalleID);

            VisaStatus(
                "Privatlektionen är öppnad för ändring. " +
                "Ändringen gäller samtliga kvarvarande deltagare.");
        }
        finally
        {
            Arbetar = false;
        }
    }

    private void RensaDeltagaruppgifter()
    {
        Fornamn1 = Efternamn1 = Fornamn2 = Efternamn2 = string.Empty;
        Fodelsedatum1 = Fodelsedatum2 = null;
        TvaDeltagare = false;
    }

    private void AvslutaAndring()
    {
        _andringsunderlag = null;
        Bokningsval.SkapaNyBokning = true;

        RensaDeltagaruppgifter();
        UppdateraAndringslage();
    }

    private void AvbrytAndring()
    {
        if (Arbetar)
            return;

        AvslutaAndring();

        VisaStatus(
            "Ändringsläget har stängts. Inga ändringar har sparats.");
    }

    private async Task SparaAndringAsync(
        PrivatlektionsAndringDTO underlag,
        DateTime datum,
        string pass,
        int larareId)
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        Arbetar = true;
        VisaStatus("Sparar ändringen av privatlektionen...");

        try
        {
            var resultat = await _service.UppdateraPrivatlektionAsync(
                underlag.BokningID,
                underlag.BokningsradID,
                datum,
                pass,
                larareId,
                underlag.RowVersion,
                underlag.TillfalleRowVersion);

            VisaStatus(
                resultat.Meddelande,
                !resultat.Lyckades);

            if (!resultat.Lyckades)
                return;

            AvslutaAndring();

            try
            {
                await HamtaDataAsync();

                ValtTillfalle = Tillfallen.FirstOrDefault(t =>
                    t.SkidskoletillfalleID ==
                        underlag.SkidskoletillfalleID);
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
            VisaStatus(
                "Ändringen kunde inte bekräftas. " +
                "Kontrollera bokningsposterna i översikten innan du försöker igen.",
                true);
        }
        finally
        {
            Arbetar = false;
        }
    }

    #endregion

    // Datum och lärarval gäller nya bokningar; markerat tillfälle används endast för deltagarlistan.
    // Vid ändring öppnas underlaget separat genom OppnaForAndringAsync.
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
        VisaStatus("Hämtar privatlektioner...");

        try
        {
            await HamtaDataAsync();

            VisaStatus(Tillfallen.Count == 0
                ? "Inga privatlektioner hittades."
                : $"{Tillfallen.Count} privatlektioner hittades.");
        }
        catch (Exception)
        {
            VisaStatus(
                "Privatlektionerna kunde inte hämtas. Kontrollera anslutningen och försök igen.",
                true);
        }
        finally
        {
            Arbetar = false;
        }
    }

    private async Task HamtaDataAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        int? larareId = ValdLarare?.SkidlarareID;
        int? tillfalleId = ValtTillfalle?.SkidskoletillfalleID;

        DateTime? filter = VisaAllaDatum
            ? null
            : ValtDatum?.Date;

        var larare = await _service.HamtaAktivaLarareAsync();

        var tillfallen = await _service.HamtaPrivattillfallenAsync(
            filter);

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

    private async Task SokKunderAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        if (!KanValjaKundOchDeltagare) return;

        Arbetar = true;
        VisaStatus("Söker kunder...");

        try
        {
            int? kundId = ValdKund?.KundID;

            var kunder = await _service.HamtaKunderAsync(
                KundSokord);

            ValdKund = null;
            Kunder.Clear();

            foreach (var kund in kunder)
            {
                Kunder.Add(kund);
            }

            ValdKund = Kunder.FirstOrDefault(
                k => k.KundID == kundId);

            VisaStatus(kunder.Count == 0
                ? "Inga kunder hittades."
                : $"{kunder.Count} kunder hittades.");
        }
        catch (Exception)
        {
            VisaStatus(
                "Kunderna kunde inte hämtas. Kontrollera anslutningen och försök igen.",
                true);
        }
        finally
        {
            Arbetar = false;
        }
    }

    // PB-033: Skickar en eller två personer till servicens atomära bokning.
    private async Task BokaAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        if (Arbetar) return;

        if (!KanBoka())
        {
            VisaStatus(
                AndrarPrivatlektion
                    ? "Välj datum, pass och lärare. En inloggad användare krävs."
                    : "Välj datum, pass, lärare, kund, ett giltigt bokningsval " +
                      "och deltagarnas namn. En inloggad användare krävs.",
                true);
            return;
        }

        DateTime datum = ValtDatum!.Value.Date;
        string pass = ValtPass;
        int larareId = ValdLarare!.SkidlarareID;

        if (_andringsunderlag != null)
        {
            await SparaAndringAsync(
                _andringsunderlag,
                datum,
                pass,
                larareId);

            return;
        }

        int kundId = ValdKund!.KundID;
        int anvandareId = _anvandare!.AnvandareID;

        // PB-013: Ta en ögonblicksbild av bokningsvalet före sparningen.
        int? befintligBokningId = Bokningsval.BefintligBokningId;

        var personer = new List<PrivatlektionsDeltagareDTO>
        {
            new()
            {
                Fornamn = Fornamn1,
                Efternamn = Efternamn1,
                Fodelsedatum = Fodelsedatum1
            }
        };

        if (TvaDeltagare)
        {
            personer.Add(new PrivatlektionsDeltagareDTO
            {
                Fornamn = Fornamn2,
                Efternamn = Efternamn2,
                Fodelsedatum = Fodelsedatum2
            });
        }

        Arbetar = true;
        VisaStatus("Bokar privatlektion...");

        try
        {
            var resultat = await _service.BokaPrivatlektionAsync(
                datum,
                pass,
                larareId,
                kundId,
                anvandareId,
                personer,
                befintligBokningId);

            VisaStatus(
                resultat.Meddelande,
                !resultat.Lyckades);

            if (!resultat.Lyckades) return;

            // Behåll kund, datum och lärare, men rensa deltagaruppgifterna efter lyckad bokning.
            RensaDeltagaruppgifter();

            try
            {
                await HamtaDataAsync();

                ValtTillfalle = Tillfallen
                    .Where(t =>
                        t.StartDatumTid.Date == datum &&
                        t.Pass == pass &&
                        t.SkidlarareID == larareId &&
                        t.Status != "INSTALLD")
                    .OrderByDescending(t => t.SkidskoletillfalleID)
                    .FirstOrDefault();
            }
            catch (Exception)
            {
                VisaStatus(
                    resultat.Meddelande +
                    " Listan kunde inte uppdateras. Tryck på Uppdatera innan du bokar igen.",
                    true);
            }
        }
        catch (Exception)
        {
            VisaStatus(
                "Privatlektionen kunde inte bokas. " +
                "Kontrollera bokningsöversikten och uppdatera listan " +
                "innan du försöker igen.",
                true);
        }
        finally
        {
            Arbetar = false;
        }
    }

    // Ignorerar ett sent svar om användaren hunnit markera ett annat tillfälle.
    private async Task LaddaDeltagarlistaAsync()
    {
        if (!KanHanteraSkidskola)
        {
            return;
        }

        int laddningId = ++_listLaddningId;

        Deltagarlista.Clear();
        HarDeltagarlistaFel = false;
        DeltagarlistaStatusMeddelande = string.Empty;

        if (ValtTillfalle == null)
        {
            LaddarDeltagarlista = false;
            return;
        }

        int tillfalleId = ValtTillfalle.SkidskoletillfalleID;

        LaddarDeltagarlista = true;
        DeltagarlistaStatusMeddelande = "Hämtar deltagarlista...";

        try
        {
            var deltagare = await _service.HamtaDeltagarlistaAsync(
                tillfalleId);

            if (laddningId != _listLaddningId ||
                ValtTillfalle?.SkidskoletillfalleID != tillfalleId)
            {
                return;
            }

            foreach (var person in deltagare)
            {
                Deltagarlista.Add(person);
            }

            DeltagarlistaStatusMeddelande = deltagare.Count == 0
                ? "Inga deltagare är registrerade på tillfället."
                : $"{deltagare.Count} deltagare visas.";
        }
        catch (Exception)
        {
            if (laddningId == _listLaddningId &&
                ValtTillfalle?.SkidskoletillfalleID == tillfalleId)
            {
                HarDeltagarlistaFel = true;
                DeltagarlistaStatusMeddelande =
                    "Deltagarlistan kunde inte hämtas. Försök uppdatera den igen.";
            }
        }
        finally
        {
            if (laddningId == _listLaddningId)
            {
                LaddarDeltagarlista = false;
            }
        }
    }

    private static DateTime NastaVardag()
    {
        DateTime datum = DateTime.Today.AddDays(1);

        while (datum.DayOfWeek == DayOfWeek.Saturday ||
               datum.DayOfWeek == DayOfWeek.Sunday)
        {
            datum = datum.AddDays(1);
        }

        return datum;
    }
}