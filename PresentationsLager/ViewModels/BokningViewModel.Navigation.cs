using AffarsLager;
using CommunityToolkit.Mvvm.Input;
using System;
using System.ComponentModel;
using System.Windows.Data;

namespace PresentationsLager.ViewModels;

// Tillägg till befintlig partial-klass. Behåll alla övriga BokningViewModel-filer.
public sealed partial class BokningViewModel
{
    private string _oversiktSoktext = string.Empty;
    private ICollectionView? _filtreradeBokningar;
    private IAsyncRelayCommand? _uppdateraBokningslistaCommand;

    public string OversiktSoktext
    {
        get => _oversiktSoktext;
        set
        {
            if (SetProperty(ref _oversiktSoktext, value))
                FiltreradeBokningar.Refresh();
        }
    }

    public ICollectionView FiltreradeBokningar
    {
        get
        {
            if (_filtreradeBokningar is null)
            {
                _filtreradeBokningar = new ListCollectionView(Bokningar);
                _filtreradeBokningar.Filter = MatcharOversiktSokning;
            }
            return _filtreradeBokningar;
        }
    }

    public IAsyncRelayCommand UppdateraBokningslistaCommand =>
        _uppdateraBokningslistaCommand ??=
            new AsyncRelayCommand(UppdateraBokningarOchBetalningarAsync);

    private async System.Threading.Tasks.Task UppdateraBokningarOchBetalningarAsync()
    {
        await UppdateraOversiktAsync();
        await LaddaBetalningarAsync();
    }

    private bool MatcharOversiktSokning(object item)
    {
        if (item is not BokningLystDTO bokning)
            return false;

        bool matcharBetalning = ValtBetalningsfilter switch
        {
            "Obetalda" => bokning.Betalstatus == "OBETALD" || bokning.Betalstatus == "DELBETALD" ||
                bokning.Betalstatus == "FORSENAD" || bokning.Betalstatus == "POSTER SAKNAS",
            "Förfallna" => bokning.Betalstatus == "FORSENAD",
            "Betalda" => bokning.Betalstatus == "BETALD",
            "Betalningsuppgifter saknas" => bokning.Betalstatus == "POSTER SAKNAS" ||
                bokning.Betalstatus == "UPPGIFTER SAKNAS",
            _ => true
        };
        if (!matcharBetalning) return false;
        string text = OversiktSoktext.Trim();
        if (text.Length == 0)
            return true;

        return (bokning.Bokningsnummer ?? string.Empty).Contains(
                   text, StringComparison.OrdinalIgnoreCase) ||
               (bokning.KundNamn ?? string.Empty).Contains(
                   text, StringComparison.OrdinalIgnoreCase) ||
               (bokning.BoendeInfo ?? string.Empty).Contains(
                   text, StringComparison.OrdinalIgnoreCase);
    }
}
