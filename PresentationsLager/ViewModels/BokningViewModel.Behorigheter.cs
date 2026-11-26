using AffarsLager;

namespace PresentationsLager.ViewModels;

public sealed partial class BokningViewModel
{
    private bool HarBokningsbehorighet(Behorighet behorighet) =>
        _inloggadAnvandare != null &&
        _inloggadAnvandare.AnvandareID > 0 &&
        BehorighetsRegler.HarBehorighet(_inloggadAnvandare.Roll, behorighet);

    public bool KanLasaBokningar =>
        HarBokningsbehorighet(Behorighet.LasaBokningar);

    public bool KanHanteraBoendebokningar =>
        HarBokningsbehorighet(Behorighet.HanteraBoendebokningar);
    public bool KanHanteraReception =>
        HarBokningsbehorighet(Behorighet.HanteraReception);
    public bool KanHanteraUtrustningsposter =>
        HarBokningsbehorighet(Behorighet.HanteraUtrustning);
    public bool KanHanteraSkidskoleposter =>
        HarBokningsbehorighet(Behorighet.HanteraSkidskola);
    public bool KanHanteraBekraftelser =>
        HarBokningsbehorighet(Behorighet.HanteraBekraftelser);
    public bool KanLasaFaktureringsunderlag =>
        HarBokningsbehorighet(Behorighet.LasaFaktureringsunderlag);

    public bool KanHanteraBetalningar =>
        HarBokningsbehorighet(Behorighet.RegistreraBetalningar);

    public bool KanHanteraPostavbokning =>
        KanHanteraBoendebokningar ||
        KanHanteraUtrustningsposter ||
        KanHanteraSkidskoleposter;

    public bool KanVisaBokningsatgarder =>
        KanHanteraBoendebokningar ||
        KanHanteraBekraftelser ||
        KanLasaFaktureringsunderlag;

    private bool KanAvbokaPostEnligtRoll => ValdBokningspost?.Radtyp switch
    {
        "BOENDE" => KanHanteraBoendebokningar,
        "UTRUSTNING" => KanHanteraBoendebokningar || KanHanteraUtrustningsposter,
        "SKIDSKOLA" => KanHanteraBoendebokningar || KanHanteraSkidskoleposter,
        _ => false
    };
}
