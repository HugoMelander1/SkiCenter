using AffarsLager;
using AffärsLager.DTO;
using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed class BokningsvalViewModel : ObservableObject
{
    private readonly BokningsinnehallService _service;
    private int _laddningId;
    private int? _kundId;

    public BokningsvalViewModel(BokningsinnehallService service)
    {
        _service = service;
    }

    public ObservableCollection<BokningsvalDTO> Bokningar { get; }
        = new();

    private bool _skapaNyBokning = true;
    public bool SkapaNyBokning
    {
        get => _skapaNyBokning;
        set
        {
            if (SetProperty(ref _skapaNyBokning, value))
            {
                UppdateraValstatus();
            }
        }
    }

    private BokningsvalDTO? _valdBokning;
    public BokningsvalDTO? ValdBokning
    {
        get => _valdBokning;
        set
        {
            if (SetProperty(ref _valdBokning, value))
            {
                UppdateraValstatus();
            }
        }
    }

    private bool _laddar;
    public bool Laddar
    {
        get => _laddar;
        private set
        {
            if (SetProperty(ref _laddar, value))
            {
                UppdateraValstatus();
            }
        }
    }

    private string _felmeddelande = string.Empty;
    public string Felmeddelande
    {
        get => _felmeddelande;
        private set => SetProperty(ref _felmeddelande, value);
    }

    public bool KanValjaBefintligBokning =>
        _kundId.HasValue && !SkapaNyBokning && !Laddar;

    public bool HarGiltigtVal =>
        _kundId.HasValue &&
        !Laddar &&
        (SkapaNyBokning ||
            (ValdBokning != null &&
             ValdBokning.KundID == _kundId &&
             Bokningar.Contains(ValdBokning)));

    // Null betyder uttryckligen att en ny bokning ska skapas.
    // Anroparen måste kontrollera HarGiltigtVal före sparning.
    public int? BefintligBokningId =>
        SkapaNyBokning ? null : ValdBokning?.BokningID;

    private void UppdateraValstatus()
    {
        OnPropertyChanged(nameof(KanValjaBefintligBokning));
        OnPropertyChanged(nameof(HarGiltigtVal));
        OnPropertyChanged(nameof(BefintligBokningId));
    }

    // Kundbyte får aldrig lämna kvar en annan kunds bokningsval.
    public async Task LaddaForKundAsync(int? kundId)
    {
        int laddningId = ++_laddningId;

        _kundId = kundId.HasValue && kundId.Value > 0
            ? kundId
            : null;

        ValdBokning = null;
        Bokningar.Clear();
        Felmeddelande = string.Empty;
        Laddar = _kundId.HasValue;
        UppdateraValstatus();

        if (!_kundId.HasValue)
            return;

        int aktuellKundId = _kundId.Value;

        try
        {
            var bokningar = await _service.HamtaValbaraBokningarAsync(
                aktuellKundId);

            // Ignorera sena svar om personalen redan har bytt kund.
            if (laddningId != _laddningId)
                return;

            foreach (var bokning in bokningar)
            {
                Bokningar.Add(bokning);
            }

            UppdateraValstatus();
        }
        catch (Exception)
        {
            if (laddningId == _laddningId)
            {
                Felmeddelande =
                    "Kundens bokningar kunde inte hämtas. Sök och välj kunden igen.";
            }
        }
        finally
        {
            if (laddningId == _laddningId)
            {
                Laddar = false;
            }
        }
    }
}