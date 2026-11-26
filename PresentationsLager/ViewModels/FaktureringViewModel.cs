using AffarsLager;
using AffärsLager.DTO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Data;

namespace PresentationsLager.ViewModels;

public sealed class FaktureringViewModel : ObservableObject
{
    private readonly BokningsinnehallService _underlagsService;
    private readonly InloggadAnvandare? _inloggadAnvandare;

    public bool KanLasaUnderlag => BehorighetsRegler.HarBehorighet(
        _inloggadAnvandare?.Roll, Behorighet.LasaFaktureringsunderlag);

    // PB-035: Skapar JSON för ett sparat faktureringsunderlag.
    private readonly FakturaExportService _fakturaExportService = new();

    private readonly ObservableCollection<FaktureringsoversiktDTO>
        _oversikt = new();

    private int _underlagsLaddningId;
    private string[] _sokord = Array.Empty<string>();

    public sealed record Sorteringsval(
        string Text,
        string Egenskap,
        ListSortDirection Riktning);

    public IReadOnlyList<Sorteringsval> Sorteringsalternativ { get; } =
        new Sorteringsval[]
        {
            new(
                "Skapat: nyast först",
                "SkapadDatum",
                ListSortDirection.Descending),

            new(
                "Skapat: äldst först",
                "SkapadDatum",
                ListSortDirection.Ascending),

            new(
                "Kundnamn: A–Ö",
                "KundnamnSnapshot",
                ListSortDirection.Ascending),

            new(
                "Kundnamn: Ö–A",
                "KundnamnSnapshot",
                ListSortDirection.Descending),

            new(
                "Bokningsnummer: stigande",
                "Bokningsnummer",
                ListSortDirection.Ascending),

            new(
                "Bokningsnummer: fallande",
                "Bokningsnummer",
                ListSortDirection.Descending),

            new(
                "Belopp: högst först",
                "Totalbelopp",
                ListSortDirection.Descending),

            new(
                "Belopp: lägst först",
                "Totalbelopp",
                ListSortDirection.Ascending)
        };

    public IReadOnlyList<string> Statusalternativ { get; } =
        new[]
        {
            "Alla",
            "SKAPAT",
            "EXPORTERAT",
            "MAKULERAT"
        };

    public FaktureringViewModel(
        BokningsinnehallService underlagsService,
        InloggadAnvandare? anvandare = null)
    {
        _underlagsService = underlagsService;
        _inloggadAnvandare = anvandare;

        _valdSortering =
            Sorteringsalternativ[0];

        Underlagsvy =
            CollectionViewSource.GetDefaultView(_oversikt);

        Underlagsvy.Filter =
            FiltreraUnderlag;

        Sortera();

        UppdateraCommand =
            new AsyncRelayCommand(LaddaAsync, () => KanLasaUnderlag);

        RensaFilterCommand =
            new RelayCommand(() =>
            {
                Soktext = string.Empty;
                ValdStatus = "Alla";
            });
    }


    // ---------------------------------------------------------
    // KOMMANDON
    // ---------------------------------------------------------

    public ICollectionView Underlagsvy { get; }

    public IAsyncRelayCommand UppdateraCommand { get; }

    public IRelayCommand RensaFilterCommand { get; }


    // ---------------------------------------------------------
    // SÖKNING
    // ---------------------------------------------------------

    private string _soktext = string.Empty;

    public string Soktext
    {
        get => _soktext;

        set
        {
            if (SetProperty(
                    ref _soktext,
                    value ?? string.Empty))
            {
                _sokord =
                    _soktext.Split(
                        (char[]?)null,
                        StringSplitOptions.RemoveEmptyEntries);

                Filtrera();
            }
        }
    }


    // ---------------------------------------------------------
    // STATUSFILTER
    // ---------------------------------------------------------

    private string _valdStatus = "Alla";

    public string ValdStatus
    {
        get => _valdStatus;

        set
        {
            if (SetProperty(
                    ref _valdStatus,
                    value ?? "Alla"))
            {
                Filtrera();
            }
        }
    }


    // ---------------------------------------------------------
    // SORTERING
    // ---------------------------------------------------------

    private Sorteringsval _valdSortering;

    public Sorteringsval ValdSortering
    {
        get => _valdSortering;

        set
        {
            if (value != null &&
                SetProperty(
                    ref _valdSortering,
                    value))
            {
                Sortera();
            }
        }
    }

    public string AntalTraffarText =>
        $"{Underlagsvy.Cast<object>().Count()} underlag";


    // ---------------------------------------------------------
    // VALT UNDERLAG
    // ---------------------------------------------------------

    private FaktureringsoversiktDTO? _valdOversikt;

    public FaktureringsoversiktDTO? ValdOversikt
    {
        get => _valdOversikt;

        set
        {
            if (SetProperty(
                    ref _valdOversikt,
                    value))
            {
                _ = LaddaValtUnderlagAsync();
            }
        }
    }


    private SparatFaktureringsunderlagDTO? _valtUnderlag;

    public SparatFaktureringsunderlagDTO? ValtUnderlag
    {
        get => _valtUnderlag;

        private set
        {
            if (SetProperty(
                    ref _valtUnderlag,
                    value))
            {
                OnPropertyChanged(
                    nameof(KundhistorikMeddelande));

                _exporteraJsonCommand?
                    .NotifyCanExecuteChanged();

                ExportMeddelande =
                    string.Empty;
            }
        }
    }


    public string KundhistorikMeddelande =>
        ValtUnderlag != null &&
        !ValtUnderlag.HarKundsnapshot
            ? "Detta äldre underlag saknar sparade kunduppgifter."
            : string.Empty;


    // ---------------------------------------------------------
    // PB-035: EXPORTERA FAKTURERINGSUNDERLAG SOM JSON
    // ---------------------------------------------------------

    private AsyncRelayCommand? _exporteraJsonCommand;

    public IAsyncRelayCommand ExporteraJsonCommand =>
        _exporteraJsonCommand ??=
            new AsyncRelayCommand(
                ExporteraJsonAsync,
                KanExporteraJson);


    private string _exportMeddelande =
        string.Empty;

    public string ExportMeddelande
    {
        get => _exportMeddelande;

        private set =>
            SetProperty(
                ref _exportMeddelande,
                value);
    }


    public bool KanExporteraUnderlag =>
        _inloggadAnvandare != null &&
        _inloggadAnvandare.AnvandareID > 0 &&
        BehorighetsRegler.HarBehorighet(
            _inloggadAnvandare.Roll,
            Behorighet.ExporteraFaktureringsunderlag);

    private bool KanExporteraJson()
    {
        return
            KanExporteraUnderlag &&
            ValtUnderlag != null &&
            !LaddarUnderlag;
    }


    private async Task ExporteraJsonAsync()
    {
        if (!KanExporteraJson())
        {
            ExportMeddelande = "Välj ett underlag och kontrollera din exportbehörighet.";
            return;
        }

        var underlag = ValtUnderlag!;
        string? sparadFil = null;
        bool exportRegistrerad = false;

        try
        {
            ExportMeddelande = string.Empty;
            await _underlagsService.KontrolleraFakturaexportAsync(
                underlag.FaktureringsunderlagID);

            string json = _fakturaExportService.SkapaJson(underlag);
            var dialog = new SaveFileDialog
            {
                Title = "Exportera faktureringsunderlag",
                FileName = _fakturaExportService.SkapaFilnamn(underlag),
                DefaultExt = ".json",
                Filter = "JSON-fil (*.json)|*.json"
            };

            if (dialog.ShowDialog() != true)
                return;

            await _underlagsService.KontrolleraFakturaexportAsync(
                underlag.FaktureringsunderlagID);

            await File.WriteAllTextAsync(dialog.FileName, json);
            sparadFil = dialog.FileName;

            byte[] filinnehall = await File.ReadAllBytesAsync(dialog.FileName);
            string filhash = Convert.ToHexString(SHA256.HashData(filinnehall));

            await _underlagsService.RegistreraFakturaexportAsync(
                underlag.FaktureringsunderlagID,
                Path.GetFileName(dialog.FileName),
                filhash,
                _inloggadAnvandare!.AnvandareID);

            exportRegistrerad = true;
            await LaddaAsync();
            ExportMeddelande =
                $"Underlaget exporterades som {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception ex)
        {
            ExportMeddelande = sparadFil == null
                ? $"Exporten misslyckades: {ex.GetBaseException().Message}"
                : exportRegistrerad
                    ? $"Exporten är sparad och registrerad, men vyn kunde inte uppdateras: {ex.GetBaseException().Message}"
                    : $"Filen sparades som {Path.GetFileName(sparadFil)}, men exporten kunde inte registreras: {ex.GetBaseException().Message}";
        }
    }

    // ---------------------------------------------------------
    // LADDNING
    // ---------------------------------------------------------

    private bool _laddarOversikt;

    public bool LaddarOversikt
    {
        get => _laddarOversikt;

        private set
        {
            if (SetProperty(
                    ref _laddarOversikt,
                    value))
            {
                OnPropertyChanged(
                    nameof(KanValjaUnderlag));
            }
        }
    }

    public bool KanValjaUnderlag =>
        KanLasaUnderlag && !LaddarOversikt;


    private bool _laddarUnderlag;

    public bool LaddarUnderlag
    {
        get => _laddarUnderlag;

        private set
        {
            if (SetProperty(
                    ref _laddarUnderlag,
                    value))
            {
                _exporteraJsonCommand?
                    .NotifyCanExecuteChanged();
            }
        }
    }


    // ---------------------------------------------------------
    // FELMEDDELANDEN
    // ---------------------------------------------------------

    private string _oversiktsFel =
        string.Empty;

    public string OversiktsFel
    {
        get => _oversiktsFel;

        private set =>
            SetProperty(
                ref _oversiktsFel,
                value);
    }


    private string _underlagsFel =
        string.Empty;

    public string UnderlagsFel
    {
        get => _underlagsFel;

        private set =>
            SetProperty(
                ref _underlagsFel,
                value);
    }


    // ---------------------------------------------------------
    // FILTRERING
    // ---------------------------------------------------------

    private bool FiltreraUnderlag(
        object item)
    {
        if (item is not
            FaktureringsoversiktDTO rad)
        {
            return false;
        }

        if (ValdStatus != "Alla" &&
            rad.Status != ValdStatus)
        {
            return false;
        }

        string[] falt =
        {
            rad.Underlagsnummer,
            rad.Bokningsnummer,
            rad.KundnummerSnapshot
                ?? string.Empty,
            rad.KundnamnSnapshot
                ?? string.Empty
        };

        return _sokord.All(
            ord =>
                falt.Any(
                    f =>
                        f.Contains(
                            ord,
                            StringComparison
                                .CurrentCultureIgnoreCase)));
    }


    private void Filtrera()
    {
        Underlagsvy.Refresh();

        if (ValdOversikt != null &&
            !Underlagsvy.Contains(
                ValdOversikt))
        {
            ValdOversikt = null;
        }

        OnPropertyChanged(
            nameof(AntalTraffarText));
    }


    // ---------------------------------------------------------
    // SORTERING
    // ---------------------------------------------------------

    private void Sortera()
    {
        using (
            Underlagsvy.DeferRefresh())
        {
            Underlagsvy
                .SortDescriptions
                .Clear();

            Underlagsvy
                .SortDescriptions
                .Add(
                    new SortDescription(
                        ValdSortering
                            .Egenskap,

                        ValdSortering
                            .Riktning));

            Underlagsvy
                .SortDescriptions
                .Add(
                    new SortDescription(
                        nameof(
                            FaktureringsoversiktDTO
                                .FaktureringsunderlagID),

                        ListSortDirection
                            .Descending));
        }
    }


    // ---------------------------------------------------------
    // HÄMTA ÖVERSIKT
    // ---------------------------------------------------------

    // Anropas från navigeringen
    // och från knappen Uppdatera.
    public async Task LaddaAsync()
    {
        if (!KanLasaUnderlag || LaddarOversikt)
        {
            return;
        }

        LaddarOversikt = true;

        OversiktsFel =
            string.Empty;

        try
        {
            var lista =
                await _underlagsService
                    .HamtaFaktureringsoversiktAsync();

            int? valtId =
                ValdOversikt?
                    .FaktureringsunderlagID;

            // Återställ först så att äldre
            // underlag inte ligger kvar.
            ValdOversikt = null;

            _oversikt.Clear();

            foreach (var rad in lista)
            {
                _oversikt.Add(rad);
            }

            OnPropertyChanged(
                nameof(AntalTraffarText));

            // Försök välja samma underlag igen.
            ValdOversikt =
                Underlagsvy
                    .Cast<FaktureringsoversiktDTO>()
                    .FirstOrDefault(
                        u =>
                            u.FaktureringsunderlagID ==
                            valtId);
        }
        catch (Exception)
        {
            OversiktsFel =
                "Underlagslistan kunde inte hämtas. " +
                "Försök uppdatera igen.";
        }
        finally
        {
            LaddarOversikt = false;
        }
    }


    // ---------------------------------------------------------
    // HÄMTA VALT SPARAT UNDERLAG
    // ---------------------------------------------------------

    private async Task LaddaValtUnderlagAsync()
    {
        int laddningId =
            ++_underlagsLaddningId;

        var vald =
            ValdOversikt;

        ValtUnderlag =
            null;

        UnderlagsFel =
            string.Empty;

        LaddarUnderlag =
            KanLasaUnderlag && vald != null;

        if (!KanLasaUnderlag || vald == null)
        {
            return;
        }

        try
        {
            var lista =
                await _underlagsService
                    .HamtaSparadeFaktureringsunderlagAsync(
                        vald.BokningID);

            // Sena svar får inte ersätta
            // underlagen för en nyvald bokning.
            if (laddningId !=
                _underlagsLaddningId)
            {
                return;
            }

            ValtUnderlag =
                lista.SingleOrDefault(
                    u =>
                        u.FaktureringsunderlagID ==
                        vald.FaktureringsunderlagID);

            if (ValtUnderlag == null)
            {
                UnderlagsFel =
                    "Underlaget finns inte längre. " +
                    "Uppdatera listan.";
            }
        }
        catch (Exception)
        {
            if (laddningId ==
                _underlagsLaddningId)
            {
                UnderlagsFel =
                    "Underlaget kunde inte hämtas. " +
                    "Uppdatera vyn och försök igen.";
            }
        }
        finally
        {
            if (laddningId ==
                _underlagsLaddningId)
            {
                LaddarUnderlag =
                    false;
            }
        }
    }
}