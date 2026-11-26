using System;
using System.Collections.Generic;
using System.Linq;

namespace AffärsLager.DTO;

public sealed record SparatFaktureringsunderlagDTO
{
    public int FaktureringsunderlagID { get; init; }
    public int BokningID { get; init; }
    public string Underlagsnummer { get; init; } = string.Empty;
    public int Version { get; init; }
    public DateTime SkapadDatum { get; init; }
    public string Status { get; init; } = string.Empty;
    public decimal RabattTotal { get; init; }
    public decimal MomsTotal { get; init; }
    public decimal Totalbelopp { get; init; }

    // Historiska kunduppgifter. Null på äldre underlag utan ögonblicksbild.
    public int? KundIDSnapshot { get; init; }
    public string? KundnummerSnapshot { get; init; }
    public string? KundtypSnapshot { get; init; }
    public string? KundnamnSnapshot { get; init; }
    public string? OrganisationsnummerSnapshot { get; init; }
    public string? KontaktpersonSnapshot { get; init; }
    public string? AdressSnapshot { get; init; }
    public string? PostnummerSnapshot { get; init; }
    public string? OrtSnapshot { get; init; }
    public string? EpostSnapshot { get; init; }
    public string? TelefonnummerSnapshot { get; init; }

    public bool HarKundsnapshot =>
        KundIDSnapshot.HasValue &&
        !string.IsNullOrWhiteSpace(KundnummerSnapshot) &&
        !string.IsNullOrWhiteSpace(KundnamnSnapshot);

    public IReadOnlyList<FaktureringsradDTO> Rader { get; init; }
        = Array.Empty<FaktureringsradDTO>();

    public decimal TotalExklusiveMoms => Totalbelopp - MomsTotal;

    public decimal DifferensMotRader =>
        Totalbelopp - Rader.Sum(r => r.BeloppInklusiveMoms);

    public string Visningstext =>
        $"Version {Version} – {SkapadDatum:yyyy-MM-dd HH:mm} UTC – {Status}";
}