using System;

namespace AffärsLager.DTO;

public sealed record SkidskoleOmbokningDTO
{
    public int BokningID { get; init; }
    public int BokningsradID { get; init; }
    public int KundID { get; init; }
    public int DeltagareID { get; init; }
    public int NuvarandeTillfalleID { get; init; }

    public string Bokningsnummer { get; init; } = string.Empty;
    public string Deltagarnamn { get; init; } = string.Empty;
    public string Niva { get; init; } = string.Empty;

    public DateTime StartDatumTid { get; init; }
    public DateTime SlutDatumTid { get; init; }

    public decimal Radbelopp { get; init; }

    public byte[] RowVersion { get; init; } = Array.Empty<byte>();

    public string NivaNamn => Niva switch
    {
        "GRON" => "Grön",
        "BLA" => "Blå",
        "ROD" => "Röd",
        "SVART" => "Svart",
        _ => Niva
    };
}