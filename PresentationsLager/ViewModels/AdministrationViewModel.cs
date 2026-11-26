using AffarsLager;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Data;

namespace PresentationsLager.ViewModels;

public sealed partial class AdministrationViewModel : ObservableObject
{
    private readonly AdministrationsService _service;
    private readonly InloggadAnvandare? _anvandare;
    private static readonly CultureInfo Kultur = CultureInfo.GetCultureInfo("sv-SE");

    public AdministrationViewModel(AdministrationsService service, InloggadAnvandare? anvandare)
    {
        _service = service;
        _anvandare = anvandare;
        Prisvy = CollectionViewSource.GetDefaultView(Priser);
        Prisvy.Filter = FiltreraPris;
    }

    public bool KanAdministrera => _anvandare != null && _anvandare.AnvandareID > 0 &&
        BehorighetsRegler.HarBehorighet(_anvandare.Roll, Behorighet.HanteraGrunddata);
    public bool KanAnvandaFormular => KanAdministrera && !Arbetar;
    public bool KanSparaPris => KanAnvandaFormular && ValtPris?.Aktiv == true;
    public bool KanSparaArtikel => KanAnvandaFormular && ValdArtikel != null;
    public bool KanSkapaKonto => KanAnvandaFormular && ValdRoll != null &&
        !string.IsNullOrWhiteSpace(NyttAnvandarnamn);

    public ObservableCollection<AdministrationsPrisDTO> Priser { get; } = new();
    public ObservableCollection<AdministrationsArtikelDTO> Artiklar { get; } = new();
    public ObservableCollection<AdministrationsRollDTO> Roller { get; } = new();
    public ObservableCollection<AdministrationsAnvandareDTO> Anvandare { get; } = new();
    public ICollectionView Prisvy { get; }

    [ObservableProperty] private bool _arbetar;
    [ObservableProperty] private bool _harFel;
    [ObservableProperty] private string _meddelande = "Välj en flik för att ändra priser, artiklar eller skapa användarkonton.";
    [ObservableProperty] private string _soktext = "";
    [ObservableProperty] private bool _visaHistoriskaPriser;
    [ObservableProperty] private AdministrationsPrisDTO? _valtPris;
    [ObservableProperty] private string _nyttBeloppText = "";
    [ObservableProperty] private DateTime? _gallerFran = DateTime.Today;
    [ObservableProperty] private DateTime? _gallerTill;
    [ObservableProperty] private string _prisBeskrivning = "";
    [ObservableProperty] private AdministrationsArtikelDTO? _valdArtikel;
    [ObservableProperty] private string _artikelBenamning = "";
    [ObservableProperty] private string _artikelMomsText = "";
    [ObservableProperty] private bool _artikelAktiv;
    [ObservableProperty] private string _nyttAnvandarnamn = "";
    [ObservableProperty] private string _nyttNamn = "";
    [ObservableProperty] private AdministrationsRollDTO? _valdRoll;

    partial void OnArbetarChanged(bool value)
    {
        OnPropertyChanged(nameof(KanAnvandaFormular));
        UppdateraKommandon();
    }
    partial void OnSoktextChanged(string value) => Prisvy.Refresh();
    partial void OnVisaHistoriskaPriserChanged(bool value) => Prisvy.Refresh();
    partial void OnNyttAnvandarnamnChanged(string value) => OnPropertyChanged(nameof(KanSkapaKonto));
    partial void OnValdRollChanged(AdministrationsRollDTO? value) => OnPropertyChanged(nameof(KanSkapaKonto));

    partial void OnValtPrisChanged(AdministrationsPrisDTO? value)
    {
        NyttBeloppText = value?.Belopp.ToString("0.00", Kultur) ?? "";
        GallerFran = value == null ? DateTime.Today :
            (value.GiltigFran > DateOnly.FromDateTime(DateTime.Today)
                ? value.GiltigFran.ToDateTime(TimeOnly.MinValue) : DateTime.Today);
        GallerTill = value?.GiltigTill.HasValue == true &&
            value.GiltigTill.Value >= DateOnly.FromDateTime(GallerFran.Value)
                ? value.GiltigTill.Value.ToDateTime(TimeOnly.MinValue) : null;
        PrisBeskrivning = value?.Beskrivning ?? "";
        OnPropertyChanged(nameof(KanSparaPris));
        SparaPrisCommand.NotifyCanExecuteChanged();
    }

    partial void OnValdArtikelChanged(AdministrationsArtikelDTO? value)
    {
        ArtikelBenamning = value?.Benamning ?? "";
        ArtikelMomsText = value?.MomsProcent.ToString("0.##", Kultur) ?? "";
        ArtikelAktiv = value?.Aktiv ?? false;
        OnPropertyChanged(nameof(KanSparaArtikel));
        SparaArtikelCommand.NotifyCanExecuteChanged();
    }

    private void UppdateraKommandon()
    {
        OnPropertyChanged(nameof(KanSparaPris));
        OnPropertyChanged(nameof(KanSparaArtikel));
        OnPropertyChanged(nameof(KanSkapaKonto));
        UppdateraCommand.NotifyCanExecuteChanged();
        SparaPrisCommand.NotifyCanExecuteChanged();
        SparaArtikelCommand.NotifyCanExecuteChanged();
    }

    private bool FiltreraPris(object item)
    {
        if (item is not AdministrationsPrisDTO pris) return false;
        if (!VisaHistoriskaPriser && (!pris.Aktiv ||
            pris.GiltigTill.HasValue && pris.GiltigTill.Value < DateOnly.FromDateTime(DateTime.Today)))
            return false;
        var ord = Soktext.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        string falt = $"{pris.Artikelkod} {pris.Benamning} {pris.Kategori} {pris.Villkor}";
        return ord.All(o => falt.Contains(o, StringComparison.CurrentCultureIgnoreCase));
    }

    [RelayCommand(CanExecute = nameof(KanAnvandaFormular))]
    public async Task UppdateraAsync()
    {
        if (!KanAnvandaFormular) return;
        Arbetar = true;
        try
        {
            await LaddaPrisOchArtiklarAsync();
            var roller = await _service.HamtaRollerAsync();
            Roller.Clear();
            foreach (var roll in roller) Roller.Add(roll);
            ValdRoll = Roller.FirstOrDefault(r => r.Namn == "Reception") ?? Roller.FirstOrDefault();
            await LaddaAnvandareAsync();
            Visa("Administration uppdaterad.");
        }
        catch (Exception ex) { VisaFel(ex); }
        finally { Arbetar = false; }
    }

    private async Task LaddaPrisOchArtiklarAsync()
    {
        int? prisId = ValtPris?.PrisregelID;
        int? artikelId = ValdArtikel?.ArtikelID;
        var priser = await _service.HamtaPriserAsync();
        var artiklar = await _service.HamtaArtiklarAsync();
        ValtPris = null;
        ValdArtikel = null;
        Priser.Clear();
        Artiklar.Clear();
        foreach (var pris in priser) Priser.Add(pris);
        foreach (var artikel in artiklar) Artiklar.Add(artikel);
        Prisvy.Refresh();
        ValtPris = Priser.FirstOrDefault(p => p.PrisregelID == prisId);
        ValdArtikel = Artiklar.FirstOrDefault(a => a.ArtikelID == artikelId);
    }

    private async Task LaddaAnvandareAsync()
    {
        var lista = await _service.HamtaAnvandareAsync();
        Anvandare.Clear();
        foreach (var anvandare in lista) Anvandare.Add(anvandare);
    }

    [RelayCommand(CanExecute = nameof(KanSparaPris))]
    private async Task SparaPrisAsync()
    {
        if (!KanSparaPris) return;
        if (!decimal.TryParse(NyttBeloppText, NumberStyles.Number, Kultur, out decimal belopp) || !GallerFran.HasValue)
        {
            Visa("Ange ett pris med svensk decimal, exempelvis 1200,00, och välj startdatum.", true);
            return;
        }
        var valt = ValtPris!;
        DateTime fran = GallerFran.Value;
        Arbetar = true;
        try
        {
            await _service.AndraPrisAsync(valt.PrisregelID, valt.RowVersion, belopp,
                fran, GallerTill, PrisBeskrivning);
            try
            {
                await LaddaPrisOchArtiklarAsync();
                ValtPris = Priser.Where(p => p.ArtikelID == valt.ArtikelID && p.Aktiv &&
                    p.GiltigFran == DateOnly.FromDateTime(fran) && p.Belopp == belopp)
                    .OrderByDescending(p => p.PrisregelID).FirstOrDefault();
                Visa("Det nya priset är sparat. Befintliga bokningars priser har inte ändrats.");
            }
            catch { Visa("Priset sparades, men listan kunde inte uppdateras. Tryck Uppdatera innan nästa ändring.", true); }
        }
        catch (Exception ex) { VisaFel(ex); }
        finally { Arbetar = false; }
    }

    [RelayCommand(CanExecute = nameof(KanSparaArtikel))]
    private async Task SparaArtikelAsync()
    {
        if (!KanSparaArtikel) return;
        if (!decimal.TryParse(ArtikelMomsText, NumberStyles.Number, Kultur, out decimal moms))
        {
            Visa("Ange en giltig momssats, exempelvis 12 eller 25.", true);
            return;
        }
        var vald = ValdArtikel!;
        Arbetar = true;
        try
        {
            await _service.SparaArtikelAsync(vald.ArtikelID, vald.RowVersion,
                ArtikelBenamning, moms, ArtikelAktiv);
            try { await LaddaPrisOchArtiklarAsync(); Visa("Artikelns grunduppgifter är sparade."); }
            catch { Visa("Artikeln sparades, men listan kunde inte uppdateras. Tryck Uppdatera.", true); }
        }
        catch (Exception ex) { VisaFel(ex); }
        finally { Arbetar = false; }
    }

    public async Task<bool> SkapaAnvandareAsync(string losenord, string bekraftelse)
    {
        if (!KanSkapaKonto) return false;
        if (losenord != bekraftelse)
        {
            Visa("Lösenorden stämmer inte överens.", true);
            return false;
        }
        string anvandarnamn = NyttAnvandarnamn;
        Arbetar = true;
        try
        {
            await _service.SkapaAnvandareAsync(anvandarnamn, NyttNamn, ValdRoll!.RollID, losenord);
            NyttAnvandarnamn = "";
            NyttNamn = "";
            try { await LaddaAnvandareAsync(); Visa($"Kontot {anvandarnamn.Trim()} är skapat och kan logga in."); }
            catch { Visa("Kontot skapades, men listan kunde inte uppdateras. Tryck Uppdatera.", true); }
            return true;
        }
        catch (Exception ex) { VisaFel(ex); return false; }
        finally { Arbetar = false; }
    }

    private void Visa(string text, bool fel = false) { HarFel = fel; Meddelande = text; }
    private void VisaFel(Exception ex)
    {
        string text = ex is ArgumentException or InvalidOperationException or UnauthorizedAccessException or DbUpdateConcurrencyException
            ? ex.Message : "Åtgärden kunde inte slutföras. Uppdatera listan och försök igen.";
        Visa(text, true);
    }
}
