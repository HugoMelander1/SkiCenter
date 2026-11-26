using AffärsLager.DTO;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

// Historikdelen tillhör samma BokningViewModel som förhandsvisningen.
public sealed partial class BokningViewModel
{
    public ObservableCollection<SparatFaktureringsunderlagDTO> SparadeUnderlag
    { get; } = new();

    private SparatFaktureringsunderlagDTO? _valtSparatUnderlag;

    public SparatFaktureringsunderlagDTO? ValtSparatUnderlag
    {
        get => _valtSparatUnderlag;
        set => SetProperty(ref _valtSparatUnderlag, value);
    }

    private string _sparadeUnderlagMeddelande = string.Empty;

    public string SparadeUnderlagMeddelande
    {
        get => _sparadeUnderlagMeddelande;
        private set => SetProperty(
            ref _sparadeUnderlagMeddelande,
            value);
    }

    private AsyncRelayCommand? _hamtaSparadeUnderlagCommand;

    public IAsyncRelayCommand HamtaSparadeUnderlagCommand =>
        _hamtaSparadeUnderlagCommand ??=
            new AsyncRelayCommand(
                HamtaSparadeUnderlagAsync);

    private void RensaSparadeUnderlag()
    {
        ValtSparatUnderlag = null;
        SparadeUnderlag.Clear();
        SparadeUnderlagMeddelande = string.Empty;
    }

    private async Task HamtaSparadeUnderlagAsync()
    {
        if (!VisarFaktureringsunderlag ||
            Faktureringsunderlag == null ||
            Faktureringsunderlag.BokningID !=
                ValdBokningIÖversikt?.BokningID)
        {
            return;
        }

        int bokningId =
            Faktureringsunderlag.BokningID;

        int laddningId =
            _underlagsLaddningId;

        RensaSparadeUnderlag();

        try
        {
            var lista =
                await _bokningsinnehallService
                    .HamtaSparadeFaktureringsunderlagAsync(
                        bokningId);

            // Ett sent svar får inte visas under
            // en annan bokning.
            if (laddningId !=
                    _underlagsLaddningId ||
                ValdBokningIÖversikt?.BokningID !=
                    bokningId)
            {
                return;
            }

            foreach (var underlag in lista)
            {
                SparadeUnderlag.Add(underlag);
            }

            ValtSparatUnderlag =
                lista.Count > 0
                    ? lista[0]
                    : null;

            if (lista.Count == 0)
            {
                SparadeUnderlagMeddelande =
                    "Bokningen har inga sparade underlag.";
            }
        }
        catch (Exception)
        {
            if (laddningId ==
                _underlagsLaddningId)
            {
                SparadeUnderlagMeddelande =
                    "Sparade underlag kunde inte hämtas. " +
                    "Försök igen.";
            }
        }
    }
}