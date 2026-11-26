using System;

namespace AffärsLager.DTO;

// PB-032: Läsmodell för deltagarlistan på ett skidskoletillfälle.
public sealed record SkidskoleDeltagareDTO
{
    public int SkidskoledeltagandeID { get; init; }

    public int DeltagareID { get; init; }

    public string Namn { get; init; } = string.Empty;

    public DateOnly? Fodelsedatum { get; init; }

    public string Niva { get; init; } = string.Empty;

    public string Kundnummer { get; init; } = string.Empty;

    public string KundNamn { get; init; } = string.Empty;

    public string Bokningsnummer { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public string NivaNamn => Niva switch
    {
        "GRON" => "Grön",
        "BLA" => "Blå",
        "ROD" => "Röd",
        "SVART" => "Svart",
        "PRIVAT" => "Privat",
        _ => Niva
    };
}