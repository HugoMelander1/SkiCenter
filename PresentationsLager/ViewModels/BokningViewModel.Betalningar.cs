using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed partial class BokningViewModel
{
    private BetalningsViewModel? _betalningar;
    public BetalningsViewModel? Betalningar
    {
        get => _betalningar;
        private set => SetProperty(ref _betalningar, value);
    }
    private string _betalningsfilter = "Alla";
    public IReadOnlyList<string> BetalningsfilterAlternativ { get; } =
        new[] { "Alla", "Obetalda", "Förfallna", "Betalda", "Betalningsuppgifter saknas" };
    public string ValtBetalningsfilter
    {
        get => _betalningsfilter;
        set { if (SetProperty(ref _betalningsfilter, value)) FiltreradeBokningar.Refresh(); }
    }
    public void AnslutBetalningar(BetalningsViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        if (Betalningar is not null) Betalningar.DataUppdaterad -= BetalningarUppdaterade;
        PropertyChanged -= BetalningsvalAndrat;
        Betalningar = vm;
        vm.DataUppdaterad += BetalningarUppdaterade;
        PropertyChanged += BetalningsvalAndrat;
        vm.VisaBokning(ValdBokningIÖversikt?.BokningID);
    }
    private void BetalningsvalAndrat(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ValdBokningIÖversikt))
            Betalningar?.VisaBokning(ValdBokningIÖversikt?.BokningID);
    }
    public async Task LaddaBetalningarAsync()
    {
        if (Betalningar is not null) await Betalningar.LaddaAsync();
    }
    private void BetalningarUppdaterade()
    {
        int? valtId = ValdBokningIÖversikt?.BokningID;
        for (int i = 0; i < Bokningar.Count; i++)
        {
            var bokning = Bokningar[i];
            var rader = Betalningar!.AllaBetalningar.Where(p => p.BokningID == bokning.BokningID).ToList();
            string status;
            decimal? kvar = null;
            if (rader.Count == 0) status = "UPPGIFTER SAKNAS";
            else
            {
                kvar = rader[0].KvarAttBetala;
                if (rader.All(p => p.Status == "MAKULERAD")) status = "MAKULERAD";
                else if (rader.Any(p => p.Status == "BETALNINGSPOSTER SAKNAS")) status = "POSTER SAKNAS";
                else if (kvar == 0m) status = "BETALD";
                else if (rader.Any(p => p.ArForfallen)) status = "FORSENAD";
                else if (rader[0].RegistreratBetalt > 0m) status = "DELBETALD";
                else status = "OBETALD";
            }
            Bokningar[i] = bokning with { Betalstatus = status, KvarAttBetala = kvar };
        }
        FiltreradeBokningar.Refresh();
        ValdBokningIÖversikt = Bokningar.FirstOrDefault(b => b.BokningID == valtId);
        Betalningar?.VisaBokning(ValdBokningIÖversikt?.BokningID);
    }
}
