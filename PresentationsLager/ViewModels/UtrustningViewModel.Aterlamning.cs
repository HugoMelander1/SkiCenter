using AffarsLager;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed partial class UtrustningViewModel
{
    public ObservableCollection<AterlamningskundDTO> Aterlamningskunder { get; } = new();
    public ObservableCollection<AterlamningsbokningDTO> Aterlamningsbokningar { get; } = new();
    public ObservableCollection<AterlamningspostDTO> Aterlamningsutrustning { get; } = new();
    private List<AterlamningspostDTO> _kundensAterlamningsposter = new();
    private int _aterlamningsRequest;
    private bool _aterlamningsposterHamtade;

    public IAsyncRelayCommand SokAterlamningskunderCommand { get; }
    public IAsyncRelayCommand UppdateraAterlamningskundCommand { get; }
    public IAsyncRelayCommand RegistreraAterlamningCommand { get; }

    private string _aterlamningssoktext = string.Empty;
    public string Aterlamningssoktext
    {
        get => _aterlamningssoktext;
        set => SetProperty(ref _aterlamningssoktext, value);
    }

    private bool _aterlamningLaddar;
    public bool AterlamningLaddar
    {
        get => _aterlamningLaddar;
        private set
        {
            if (SetProperty(ref _aterlamningLaddar, value))
            {
                UppdateraAterlamningskommandon();
                OnPropertyChanged(nameof(ValdBokningsAterlamningsinfo));
            }
        }
    }
    public bool KanValjaAterlamning => !Arbetar && !AterlamningLaddar;

    private string _aterlamningsmeddelande = "Sök kund på namn eller kundnummer. Lämna sökfältet tomt och tryck Sök för att visa alla aktiva kunder.";
    public string Aterlamningsmeddelande
    {
        get => _aterlamningsmeddelande;
        private set => SetProperty(ref _aterlamningsmeddelande, value);
    }

    private AterlamningskundDTO? _valdAterlamningskund;
    public AterlamningskundDTO? ValdAterlamningskund
    {
        get => _valdAterlamningskund;
        set
        {
            if (!SetProperty(ref _valdAterlamningskund, value)) return;
            RensaAterlamningsbokningar();
            UppdateraAterlamningskommandon();
            if (value != null) _ = LaddaKundensAterlamningarAsync();
            else
            {
                ++_aterlamningsRequest;
                AterlamningLaddar = false;
            }
        }
    }

    private AterlamningsbokningDTO? _valdAterlamningsbokning;
    public AterlamningsbokningDTO? ValdAterlamningsbokning
    {
        get => _valdAterlamningsbokning;
        set
        {
            if (!SetProperty(ref _valdAterlamningsbokning, value)) return;
            ValdAterlamningspost = null;
            BekraftarAterlamning = false;
            Aterlamningsutrustning.Clear();
            if (value != null && value.KundID == ValdAterlamningskund?.KundID)
                foreach (var post in _kundensAterlamningsposter.Where(p => p.BokningID == value.BokningID))
                    Aterlamningsutrustning.Add(post);
            OnPropertyChanged(nameof(ValdBokningsAterlamningsinfo));
        }
    }

    public string ValdBokningsAterlamningsinfo => ValdAterlamningsbokning == null
        ? "Markera en bokningsrad ovan för att se utrustningen."
        : AterlamningLaddar ? "Hämtar utrustning..."
        : !_aterlamningsposterHamtade ? "Utrustningsuppgifterna kunde inte hämtas. Tryck Uppdatera vald kund."
        : Aterlamningsutrustning.Count == 0
            ? "Bokningen har ingen utlämnad utrustning kvar att återlämna. Reserverad utrustning behöver lämnas ut först."
            : $"{Aterlamningsutrustning.Count} exemplar finns kvar att återlämna på bokning {ValdAterlamningsbokning.Bokningsnummer}.";

    private AterlamningspostDTO? _valdAterlamningspost;
    public AterlamningspostDTO? ValdAterlamningspost
    {
        get => _valdAterlamningspost;
        set
        {
            if (!SetProperty(ref _valdAterlamningspost, value)) return;
            BekraftarAterlamning = false;
            RegistreraAterlamningCommand.NotifyCanExecuteChanged();
        }
    }

    private bool _bekraftarAterlamning;
    public bool BekraftarAterlamning
    {
        get => _bekraftarAterlamning;
        set
        {
            if (SetProperty(ref _bekraftarAterlamning, value))
                RegistreraAterlamningCommand.NotifyCanExecuteChanged();
        }
    }

    private void UppdateraAterlamningskommandon()
    {
        OnPropertyChanged(nameof(KanValjaAterlamning));
        SokAterlamningskunderCommand.NotifyCanExecuteChanged();
        UppdateraAterlamningskundCommand.NotifyCanExecuteChanged();
        RegistreraAterlamningCommand.NotifyCanExecuteChanged();
    }

    private void RensaAterlamningsbokningar()
    {
        ValdAterlamningsbokning = null;
        ValdAterlamningspost = null;
        BekraftarAterlamning = false;
        _aterlamningsposterHamtade = false;
        _kundensAterlamningsposter.Clear();
        OnPropertyChanged(nameof(ValdBokningsAterlamningsinfo));
        Aterlamningsbokningar.Clear();
        Aterlamningsutrustning.Clear();
    }

    private async Task SokAterlamningskunderAsync()
    {
        if (!KanValjaAterlamning) return;
        string text = Aterlamningssoktext;
        ValdAterlamningskund = null;
        RensaAterlamningsbokningar();
        Aterlamningskunder.Clear();
        int request = ++_aterlamningsRequest;
        AterlamningLaddar = true;
        Aterlamningsmeddelande = "Söker kunder...";
        try
        {
            var kunder = await _service.SokAterlamningskunderAsync(text);
            if (request != _aterlamningsRequest) return;
            foreach (var kund in kunder) Aterlamningskunder.Add(kund);
            Aterlamningsmeddelande = kunder.Count == 0
                ? "Inga kunder matchar sökningen."
                : $"{kunder.Count} kunder hittades. Välj kund och därefter bokning.";
        }
        catch (Exception)
        {
            if (request == _aterlamningsRequest)
                Aterlamningsmeddelande = "Kunderna kunde inte hämtas. Försök söka igen.";
        }
        finally
        {
            if (request == _aterlamningsRequest) AterlamningLaddar = false;
        }
    }

    private async Task LaddaKundensAterlamningarAsync()
    {
        int? kundId = ValdAterlamningskund?.KundID;
        int? bokningId = ValdAterlamningsbokning?.BokningID;
        int request = ++_aterlamningsRequest;
        RensaAterlamningsbokningar();
        if (!kundId.HasValue) return;
        AterlamningLaddar = true;
        Aterlamningsmeddelande = "Hämtar kundens bokningar...";
        bool bokningarHamtade = false;
        try
        {
            var bokningar = await _service.HamtaAterlamningsbokningarAsync(kundId.Value);
            if (request != _aterlamningsRequest || kundId != ValdAterlamningskund?.KundID) return;
            // Visa bokningarna även om nästa hämtning av utrustning skulle misslyckas.
            foreach (var bokning in bokningar) Aterlamningsbokningar.Add(bokning);
            bokningarHamtade = true;
            Aterlamningsmeddelande = "Hämtar utrustningsuppgifter...";
            var poster = await _service.HamtaAterlamningsposterAsync(kundId.Value);
            if (request != _aterlamningsRequest || kundId != ValdAterlamningskund?.KundID) return;
            _kundensAterlamningsposter = poster;
            _aterlamningsposterHamtade = true;
            Aterlamningsbokningar.Clear();
            foreach (var bokning in bokningar)
            {
                var tillhorande = poster.Where(p => p.BokningID == bokning.BokningID).ToList();
                Aterlamningsbokningar.Add(bokning with
                {
                    AntalUte = tillhorande.Count,
                    AntalForsenade = tillhorande.Count(p => p.ArForsenad)
                });
            }
            ValdAterlamningsbokning = Aterlamningsbokningar.FirstOrDefault(b => b.BokningID == bokningId);
            Aterlamningsmeddelande = bokningar.Count == 0
                ? "Kunden hittades, men har inga bokningar."
                : $"{bokningar.Count} bokningar visas. Markera en bokningsrad. " +
                    $"Totalt {poster.Count} exemplar kvar att återlämna.";
        }
        catch (Exception)
        {
            if (request == _aterlamningsRequest)
                Aterlamningsmeddelande = bokningarHamtade
                    ? "Bokningarna visas, men utrustningsuppgifterna kunde inte hämtas. Tryck Uppdatera vald kund."
                    : "Kundens bokningar kunde inte hämtas. Tryck Uppdatera vald kund.";
        }
        finally
        {
            if (request == _aterlamningsRequest) AterlamningLaddar = false;
        }
    }

    private bool KanRegistreraAterlamning() => KanValjaAterlamning && BekraftarAterlamning &&
        ValdAterlamningspost != null && Aterlamningsutrustning.Contains(ValdAterlamningspost) &&
        ValdAterlamningspost.KundID == ValdAterlamningskund?.KundID &&
        ValdAterlamningspost.BokningID == ValdAterlamningsbokning?.BokningID;

    private async Task RegistreraAterlamningAsync()
    {
        if (!KanRegistreraAterlamning()) return;
        var vald = ValdAterlamningspost!;
        Arbetar = true;
        BekraftarAterlamning = false;
        Aterlamningsmeddelande = "Registrerar återlämningen...";
        try
        {
            await _service.AterlamnaUtrustningAsync(vald.UthyrningID, vald.UtrustningsenhetID);
            string besked = $"{vald.Inventarienummer} har registrerats som återlämnat på bokning {vald.Bokningsnummer}.";
            try
            {
                await LaddaKundensAterlamningarAsync();
                await UppdateraListaAsync();
                Aterlamningsmeddelande = besked + " " + Aterlamningsmeddelande;
            }
            catch (Exception)
            {
                ValdAterlamningspost = null;
                Aterlamningsmeddelande = besked + " Listan kunde inte uppdateras. Uppdatera innan nästa återlämning.";
            }
        }
        catch (InvalidOperationException ex)
        {
            ValdAterlamningspost = null;
            Aterlamningsmeddelande = ex.Message + " Uppdatera vald kund.";
        }
        catch (Exception)
        {
            ValdAterlamningspost = null;
            Aterlamningsmeddelande = "Återlämningen kunde inte bekräftas. Uppdatera vald kund och kontrollera innan du försöker igen.";
        }
        finally { Arbetar = false; }
    }
}
