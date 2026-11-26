using AffarsLager;

namespace PresentationsLager.ViewModels;

public sealed partial class MainWindowViewModel
{
    private readonly InloggadAnvandare? _inloggadAnvandare;

    private bool HarBehorighet(Behorighet behorighet) =>
        _inloggadAnvandare != null &&
        _inloggadAnvandare.AnvandareID > 0 &&
        BehorighetsRegler.HarBehorighet(_inloggadAnvandare.Roll, behorighet);

    public bool KanVisaKunder => HarBehorighet(Behorighet.LasaKunder);
    public bool KanVisaBokningar => HarBehorighet(Behorighet.LasaBokningar);
    public bool KanVisaBokaBoende => HarBehorighet(Behorighet.HanteraBoendebokningar);
    public bool KanVisaUtrustning => HarBehorighet(Behorighet.HanteraUtrustning);
    public bool KanVisaSkidskola => HarBehorighet(Behorighet.HanteraSkidskola);
    public bool KanVisaFakturering => HarBehorighet(Behorighet.LasaFaktureringsunderlag);
    public bool KanVisaBekraftelser => HarBehorighet(Behorighet.HanteraBekraftelser);
    public bool KanVisaStatistik => HarBehorighet(Behorighet.VisaStatistik);
}
