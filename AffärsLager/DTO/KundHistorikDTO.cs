using System;
using System.Collections.Generic;

namespace AffärsLager.DTO;

// PB-008: En bokning eller uthyrning som visas i kundens historik.
public sealed record KundHistorikDTO
{
    public int PostID { get; init; }

    public string Typ { get; init; } = string.Empty;

    public string Bokningsnummer { get; init; } = string.Empty;

    public DateTime Datum { get; init; }

    public DateTime? TillDatum { get; init; }

    public string Status { get; init; } = string.Empty;

    public string Beskrivning { get; init; } = string.Empty;

    public IReadOnlyList<KundHistorikRadDTO> Rader { get; init; }
        = Array.Empty<KundHistorikRadDTO>();
}

// Detaljer som kan läsas när en historikpost öppnas.
public sealed record KundHistorikRadDTO
{
    public string Beskrivning { get; init; } = string.Empty;

    public decimal Antal { get; init; }

    public decimal? Belopp { get; init; }

    public string Status { get; init; } = string.Empty;
}