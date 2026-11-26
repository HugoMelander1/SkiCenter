using System;

namespace AffärsLager.DTO;

public sealed record UtrustningspostDTO
{
    public int BokningID { get; init; }
    public int BokningsradID { get; init; }
    public int KundID { get; init; }
    public int UthyrningID { get; init; }
    public int UtrustningsenhetID { get; init; }

    public string Bokningsnummer { get; init; } = string.Empty;
    public string Inventarienummer { get; init; } = string.Empty;
    public string Kategori { get; init; } = string.Empty;

    public DateTime FranDatum { get; init; }
    public DateTime TillDatum { get; init; }

    public decimal Radbelopp { get; init; }

    public byte[] RowVersion { get; init; } = Array.Empty<byte>();
}