using AffarsLager;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed partial class UtrustningViewModel
{
    private readonly int _ekonomiAnvandareId;
    private int _utlamningsLaddning;
    public ObservableCollection<UtlamningsvalDTO> Utlamningar { get; } = new();
    public IAsyncRelayCommand UppdateraUtlamningarCommand { get; }

    private UtlamningsvalDTO? _valdUtlamning;
    public UtlamningsvalDTO? ValdUtlamning
    {
        get => _valdUtlamning;
        set
        {
            if (!SetProperty(ref _valdUtlamning, value)) return;
            ValdEkonomihantering = null;
            DirektbetalningBekraftad = false;
            Betalningsreferens = string.Empty;
            KorkortUppvisat = false;
            OnPropertyChanged(nameof(SparadEkonomitext));
            OnPropertyChanged(nameof(KanValjaEkonomihantering));
            UppdateraBokningsInfoText();
            LamnaUtCommand.NotifyCanExecuteChanged();
            AterlamnaCommand.NotifyCanExecuteChanged();
        }
    }

    private bool _laddarUtlamningar;
    public bool LaddarUtlamningar
    {
        get => _laddarUtlamningar;
        private set
        {
            if (!SetProperty(ref _laddarUtlamningar, value)) return;
            UppdateraEkonomikommandon();
        }
    }
    public bool KanRedigeraUtlamning => !Arbetar && !LaddarUtlamningar;
    public bool KanValjaEkonomihantering => KanRedigeraUtlamning &&
        ValdUtlamning?.KanLamnasUt == true;
    public string SparadEkonomitext => ValdUtlamning?.Ekonomitext ?? string.Empty;

    private string? _valdEkonomihantering;
    public string? ValdEkonomihantering
    {
        get => _valdEkonomihantering;
        set
        {
            if (!SetProperty(ref _valdEkonomihantering, value)) return;
            DirektbetalningBekraftad = false;
            Betalningsreferens = string.Empty;
            OnPropertyChanged(nameof(ArDirektbetalning));
            LamnaUtCommand.NotifyCanExecuteChanged();
        }
    }
    public bool ArDirektbetalning => ValdEkonomihantering == "DIREKTBETALD";

    private bool _direktbetalningBekraftad;
    public bool DirektbetalningBekraftad
    {
        get => _direktbetalningBekraftad;
        set
        {
            if (SetProperty(ref _direktbetalningBekraftad, value))
                LamnaUtCommand.NotifyCanExecuteChanged();
        }
    }

    private string _betalningsreferens = string.Empty;
    public string Betalningsreferens
    {
        get => _betalningsreferens;
        set => SetProperty(ref _betalningsreferens, value);
    }

    private string _utlamningsMeddelande = string.Empty;
    public string UtlamningsMeddelande
    {
        get => _utlamningsMeddelande;
        private set => SetProperty(ref _utlamningsMeddelande, value);
    }

    private void UppdateraEkonomikommandon()
    {
        OnPropertyChanged(nameof(KanRedigeraUtlamning));
        OnPropertyChanged(nameof(KanValjaEkonomihantering));
        LamnaUtCommand.NotifyCanExecuteChanged();
        AterlamnaCommand.NotifyCanExecuteChanged();
        UppdateraUtlamningarCommand.NotifyCanExecuteChanged();
    }

    // Generationsnumret hindrar sena svar för ett annat exemplar från att visas.
    private async Task LaddaUtlamningarAsync()
    {
        int generation = ++_utlamningsLaddning;
        int? enhetId = ValdStatusEnhet?.UtrustningsenhetID;
        int? tidigareVal = ValdUtlamning?.UthyrningID;
        ValdUtlamning = null;
        Utlamningar.Clear();
        ValdEkonomihantering = null;
        DirektbetalningBekraftad = false;
        KorkortUppvisat = false;
        LaddarUtlamningar = true;
        UtlamningsMeddelande = string.Empty;
        try
        {
            if (!enhetId.HasValue) return;
            var lista = await _service.HamtaUtlamningsvalAsync(enhetId.Value);
            if (generation != _utlamningsLaddning ||
                enhetId != ValdStatusEnhet?.UtrustningsenhetID) return;
            foreach (var rad in lista) Utlamningar.Add(rad);
            ValdUtlamning = lista.FirstOrDefault(r => r.UthyrningID == tidigareVal) ??
                (lista.Count == 1 ? lista[0] : null);
            UtlamningsMeddelande = lista.Count == 0 ? "Inga aktiva uthyrningsposter hittades för exemplaret." :
                lista.Count > 1 && ValdUtlamning == null ? "Välj rätt bokning och period innan utlämning eller återlämning." : string.Empty;
        }
        catch (Exception)
        {
            if (generation == _utlamningsLaddning)
                UtlamningsMeddelande = "Uthyrningarna kunde inte hämtas. Tryck Uppdatera uthyrningar.";
        }
        finally
        {
            if (generation == _utlamningsLaddning) LaddarUtlamningar = false;
        }
    }

    private bool KanLamnaUtMedEkonomi() => KanValjaEkonomihantering && _ekonomiAnvandareId > 0 &&
        ValdUtlamning != null && Utlamningar.Contains(ValdUtlamning) &&
        ValdUtlamning.UtrustningsenhetID == ValdStatusEnhet?.UtrustningsenhetID &&
        (ValdEkonomihantering == "PA_RUMMET" || (ArDirektbetalning && DirektbetalningBekraftad)) &&
        (!ArSkoterSelected || KorkortUppvisat);

    private async Task LamnaUtMedEkonomiAsync()
    {
        if (!KanLamnaUtMedEkonomi()) return;
        var vald = ValdUtlamning!;
        string val = ValdEkonomihantering!;
        bool bekraftad = DirektbetalningBekraftad;
        bool korkort = KorkortUppvisat;
        string referens = Betalningsreferens;
        Guid begaranId = Guid.NewGuid();
        Arbetar = true;
        Meddelande = "Utlämningen och ekonomihanteringen sparas...";
        try
        {
            string besked = await _service.LamnaUtMedEkonomiAsync(vald, val, bekraftad,
                korkort, _ekonomiAnvandareId, referens, begaranId);
            // Skilj en lyckad registrering från ett fel vid omladdning.
            try
            {
                await UppdateraListaAsync();
                ValdStatusEnhet = Enheter.FirstOrDefault(e => e.UtrustningsenhetID == vald.UtrustningsenhetID);
                await LaddaUtlamningarAsync();
                ValdUtlamning = Utlamningar.FirstOrDefault(u => u.UthyrningID == vald.UthyrningID);
                Meddelande = besked + (string.IsNullOrEmpty(UtlamningsMeddelande) ? "" :
                    " Kontrollera den sparade uthyrningen genom att uppdatera listan.");
            }
            catch (Exception)
            {
                Meddelande = besked + " Listan kunde inte uppdateras. Uppdatera innan nästa åtgärd.";
            }
        }
        catch (ArgumentException ex) { Meddelande = ex.Message; }
        catch (InvalidOperationException ex) { Meddelande = ex.Message; }
        catch (Exception)
        {
            Meddelande = "Utlämningen kunde inte bekräftas. Uppdatera och kontrollera utlämning och betalningsstatus innan du försöker igen.";
        }
        finally
        {
            DirektbetalningBekraftad = false;
            KorkortUppvisat = false;
            Arbetar = false;
        }
    }
}
