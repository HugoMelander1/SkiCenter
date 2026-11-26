
using AffarsLager;
using AffärsLager.DTO;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed partial class BokningViewModel
{
    private string _receptionSoktext = string.Empty;

    public string ReceptionSoktext
    {
        get => _receptionSoktext;
        set
        {
            if (SetProperty(ref _receptionSoktext, value))
                UppdateraReceptionListor();
        }
    }

    public ObservableCollection<BokningLystDTO> ReceptionSokresultat { get; } = new();

    public ObservableCollection<BokningLystDTO> DagensIncheckningar { get; } = new();

    public ObservableCollection<BokningLystDTO> DagensUtcheckningar { get; } = new();

    private bool _bekraftarGastPaPlats;

    public bool BekraftarGastPaPlats
    {
        get => _bekraftarGastPaPlats;
        set => SetProperty(ref _bekraftarGastPaPlats, value);
    }

    private string _receptionMeddelande = string.Empty;

    public string ReceptionMeddelande
    {
        get => _receptionMeddelande;
        set => SetProperty(ref _receptionMeddelande, value);
    }

    [RelayCommand(CanExecute = nameof(KanHanteraReception))]
    private async Task CheckaInAsync()
    {
        if (!KanHanteraReception)
            return;

        if (ValdBokningIÖversikt == null)
        {
            ReceptionMeddelande = "Välj en bokning först.";
            return;
        }

        if (!BekraftarGastPaPlats)
        {
            ReceptionMeddelande =
                "Bekräfta att gästen är på plats innan incheckning.";
            return;
        }

        var resultat = await _bokningsService.CheckaInAsync(
            ValdBokningIÖversikt.BokningID);

        ReceptionMeddelande = resultat.Meddelande;

        if (resultat.Lyckades)
        {
            BekraftarGastPaPlats = false;
            await LaddaBokningarAsync();
        }
    }

    private void UppdateraReceptionListor()
    {
        string soktext = ReceptionSoktext.Trim();

        var resultat = Bokningar.Where(b =>
            string.IsNullOrWhiteSpace(soktext) ||
            b.Bokningsnummer.Contains(
                soktext, StringComparison.OrdinalIgnoreCase) ||
            b.KundNamn.Contains(
                soktext, StringComparison.OrdinalIgnoreCase) ||
            b.BoendeInfo.Contains(
                soktext, StringComparison.OrdinalIgnoreCase));

        ReceptionSokresultat.Clear();

        foreach (var bokning in resultat)
            ReceptionSokresultat.Add(bokning);

        DateTime idag = DateTime.Today;

        DagensIncheckningar.Clear();
        DagensUtcheckningar.Clear();

        foreach (var bokning in Bokningar)
        {
            if (bokning.Status == "AVBOKAD")
                continue;

            if (bokning.FranDatum?.Date == idag)
                DagensIncheckningar.Add(bokning);

            if (bokning.TillDatum?.Date == idag)
                DagensUtcheckningar.Add(bokning);
        }
    }
    // PB-053: Receptionen försöker checka ut vald bokning.
    [RelayCommand(CanExecute = nameof(KanHanteraReception))]
    private async Task CheckaUtAsync()
    {
        if (!KanHanteraReception)
            return;
        var bokning = ValdBokningIÖversikt;

        if (bokning == null)
        {
            ReceptionMeddelande = "Välj en bokning först.";
            return;
        }

        try
        {
            var resultat = await _bokningsService.CheckaUtAsync(
                bokning.BokningID);

            ReceptionMeddelande = resultat.Meddelande;

            if (resultat.Lyckades)
            {
                await LaddaBokningarAsync();
                await LaddaBetalningarAsync();
            }
        }
        catch (Exception)
        {
            ReceptionMeddelande =
                "Utcheckningen kunde inte slutföras. " +
                "Uppdatera bokningen innan du försöker igen.";
        }
    }
    public ObservableCollection<UtcheckatRumDTO> UtcheckadeRum { get; } = new();

    private string _utcheckadeRumMeddelande = string.Empty;

    public string UtcheckadeRumMeddelande
    {
        get => _utcheckadeRumMeddelande;
        private set => SetProperty(
            ref _utcheckadeRumMeddelande, value);
    }

    [RelayCommand(CanExecute = nameof(KanHanteraReception))]
    private async Task UppdateraUtcheckadeRumAsync()
    {
        if (!KanHanteraReception)
            return;
        try
        {
            var lista =
                await _bokningsService.HamtaUtcheckadeRumAsync();

            ValtUtcheckatRum = null;
            UtcheckadeRum.Clear();

            foreach (var rum in lista)
                UtcheckadeRum.Add(rum);

            UtcheckadeRumMeddelande = lista.Count == 0
                ? "Inga utcheckade rum väntar på godkänd städning."
                : "Välj ett rum och markera det som städat när " +
                  "städpersonalen meddelat att det är klart.";
        }
        catch (Exception)
        {
            ValtUtcheckatRum = null;
            UtcheckadeRum.Clear();

            UtcheckadeRumMeddelande =
                "Listan kunde inte hämtas. Tryck på Uppdatera.";
        }
    }
}

