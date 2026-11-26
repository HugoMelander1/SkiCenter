using System;

namespace AffärsLager.DTO;

public sealed record BokningsvalDTO
{
    public int BokningID { get; init; }

    public int KundID { get; init; }

    public string Bokningsnummer { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public DateTime SkapadDatum { get; init; }

    public string Visningstext =>
        $"{Bokningsnummer} – {Status} – {SkapadDatum:yyyy-MM-dd}";
}