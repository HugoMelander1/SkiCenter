using System;
using System.Collections.Generic;

namespace AffärsLager.DTO;

public sealed record FaktureringsunderlagDTO
{
    public int BokningID { get; init; }
    public string Bokningsnummer { get; init; } = string.Empty;
    public string Bokningsstatus { get; init; } = string.Empty;
    public DateTime HamtningsdatumUtc { get; init; }

    public int KundID { get; init; }
    public string Kundnummer { get; init; } = string.Empty;
    public string Kundnamn { get; init; } = string.Empty;
    public string Organisationsnummer { get; init; } = string.Empty;
    public string Adress { get; init; } = string.Empty;
    public string Postnummer { get; init; } = string.Empty;
    public string Ort { get; init; } = string.Empty;
    public string Epost { get; init; } = string.Empty;

    public IReadOnlyList<FaktureringsradDTO> Rader { get; init; }
        = Array.Empty<FaktureringsradDTO>();

    // Beloppen inkluderar rabatt och eventuell separat skyddsavgift.
    public decimal RabattTotal { get; init; }
    public decimal TotalInklusiveMoms { get; init; }

    // Null betyder att momsen inte kan fastställas för hela underlaget.
    public decimal? MomsTotal { get; init; }
    public decimal? TotalExklusiveMoms { get; init; }

    public decimal SparatTotalbelopp { get; init; }
    public decimal DifferensMotSparatTotalbelopp =>
        TotalInklusiveMoms - SparatTotalbelopp;

    public bool MomsKomplett { get; init; }
}

public sealed record FaktureringsradDTO
{
    // Separata avgifter kan sakna koppling till en bokningsrad.
    public int? BokningsradID { get; init; }
    public int? ArtikelID { get; init; }
    public string Artikelkod { get; init; } = string.Empty;
    public string Beskrivning { get; init; } = string.Empty;
    public decimal Antal { get; init; }
    public decimal EnhetsprisInklusiveMoms { get; init; }
    public decimal RabattProcent { get; init; }
    public decimal RabattBelopp { get; init; }
    public decimal BeloppInklusiveMoms { get; init; }
    public decimal? MomsProcent { get; init; }
    public decimal? MomsBelopp { get; init; }
    public decimal? BeloppExklusiveMoms { get; init; }
}