using System;

namespace AffärsLager.DTO;

public sealed record FaktureringsoversiktDTO
{
    public int FaktureringsunderlagID { get; init; }
    public int BokningID { get; init; }
    public string Bokningsnummer { get; init; } = string.Empty;
    public string Underlagsnummer { get; init; } = string.Empty;
    public int Version { get; init; }
    public DateTime SkapadDatum { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? KundnummerSnapshot { get; init; }
    public string? KundnamnSnapshot { get; init; }
    public decimal Totalbelopp { get; init; }
}