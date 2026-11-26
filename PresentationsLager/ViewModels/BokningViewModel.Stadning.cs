using AffärsLager.DTO;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed partial class BokningViewModel
{
    private UtcheckatRumDTO? _valtUtcheckatRum;

    public UtcheckatRumDTO? ValtUtcheckatRum
    {
        get => _valtUtcheckatRum;
        set
        {
            if (SetProperty(ref _valtUtcheckatRum, value))
                MarkeraStadatCommand.NotifyCanExecuteChanged();
        }
    }

    private bool KanMarkeraStadat()
    {
        return KanHanteraReception &&
            ValtUtcheckatRum != null;
    }

    [RelayCommand(CanExecute = nameof(KanMarkeraStadat))]
    private async Task MarkeraStadatAsync()
    {
        var rum = ValtUtcheckatRum;

        if (!KanMarkeraStadat() || rum == null)
            return;

        try
        {
            var resultat = await _bokningsService.MarkeraStadatAsync(
                rum.BoendereservationID);

            await UppdateraUtcheckadeRumAsync();

            UtcheckadeRumMeddelande =
                resultat.Meddelande + " " + UtcheckadeRumMeddelande;
        }
        catch (Exception)
        {
            UtcheckadeRumMeddelande =
                "Städningen kunde inte bekräftas. " +
                "Uppdatera listan innan du försöker igen.";
        }
    }
}