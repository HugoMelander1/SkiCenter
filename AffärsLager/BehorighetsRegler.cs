using System;

namespace AffarsLager;

public enum Behorighet
{
    LasaKunder,
    HanteraKunder,
    HanteraForetagsvillkor,
    LasaBokningar,
    HanteraBoendebokningar,
    HanteraReception,
    HanteraUtrustning,
    HanteraSkidskola,
    RegistreraBetalningar,
    HanteraSkidshopBetalningar,
    LasaFaktureringsunderlag,
    ExporteraFaktureringsunderlag,
    HanteraBekraftelser,
    VisaStatistik,
    HanteraGrunddata
}

public static class BehorighetsRegler
{
    public static bool HarBehorighet(
        string? roll,
        Behorighet behorighet)
    {
        if (!Enum.IsDefined(behorighet))
            return false;

        return roll?.Trim() switch
        {
            "Master" => true,

            "Reception" => behorighet is
                Behorighet.LasaKunder or
                Behorighet.HanteraKunder or
                Behorighet.LasaBokningar or
                Behorighet.HanteraBoendebokningar or
                Behorighet.HanteraReception or
                Behorighet.HanteraSkidskola or
                Behorighet.RegistreraBetalningar or
                Behorighet.LasaFaktureringsunderlag or
                Behorighet.HanteraBekraftelser,

            "Skidshop" => behorighet is
                Behorighet.LasaKunder or
                Behorighet.LasaBokningar or
                Behorighet.HanteraUtrustning or
                Behorighet.HanteraSkidskola or
                Behorighet.HanteraSkidshopBetalningar,

            "Ekonomi" => behorighet is
                Behorighet.LasaKunder or
                Behorighet.LasaBokningar or
                Behorighet.RegistreraBetalningar or
                Behorighet.LasaFaktureringsunderlag or
                Behorighet.ExporteraFaktureringsunderlag or
                Behorighet.VisaStatistik,

            "Marknadschef" => behorighet is
                Behorighet.LasaKunder or
                Behorighet.HanteraForetagsvillkor or
                Behorighet.LasaBokningar or
                Behorighet.VisaStatistik,

            "Administratör" => behorighet is
                Behorighet.HanteraGrunddata,

            _ => false
        };
    }
}