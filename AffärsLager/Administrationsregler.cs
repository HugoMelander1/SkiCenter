using EntitetsLager.Database;
using System;
using System.Linq;

namespace AffarsLager;

public static class Administrationsregler
{
    public static bool KanSkapaRoll(string? skaparroll, string? nyRoll) =>
        (BehorighetsRegler.HarBehorighet(skaparroll, Behorighet.HanteraGrunddata) &&
         nyRoll is "Reception" or "Skidshop" or "Ekonomi" or "Marknadschef" or "Administratör") ||
        (skaparroll == "Master" && nyRoll == "Master");

    public static Prisregel SkapaPrisversion(
        Prisregel tidigare, decimal belopp, DateOnly fran,
        DateOnly? till, string? beskrivning, DateOnly idag)
    {
        if (!tidigare.Aktiv)
            throw new InvalidOperationException("Välj en aktiv prisregel som utgångspunkt.");
        if (belopp < 0m || belopp > 9999999999.99m || decimal.Round(belopp, 2) != belopp)
            throw new ArgumentException("Priset ska vara positivt eller noll, med högst två decimaler.");
        if (fran < idag || fran < tidigare.GiltigFran)
            throw new ArgumentException("Det nya priset får inte börja före dagens datum eller den valda prisregelns startdatum.");
        if (till.HasValue && till.Value < fran)
            throw new ArgumentException("Slutdatum får inte ligga före startdatum.");
        if (beskrivning?.Trim().Length > 250)
            throw new ArgumentException("Beskrivningen får vara högst 250 tecken.");

        return new Prisregel
        {
            ArtikelID = tidigare.ArtikelID,
            Belopp = belopp,
            Prisenhet = tidigare.Prisenhet,
            Periodkod = tidigare.Periodkod,
            GiltigFran = fran,
            GiltigTill = till,
            MinAntal = tidigare.MinAntal,
            MaxAntal = tidigare.MaxAntal,
            VeckaFran = tidigare.VeckaFran,
            VeckaTill = tidigare.VeckaTill,
            VeckodagFran = tidigare.VeckodagFran,
            VeckodagTill = tidigare.VeckodagTill,
            Beskrivning = string.IsNullOrWhiteSpace(beskrivning) ? null : beskrivning.Trim(),
            Aktiv = true
        };
    }

    public static void AvslutaTidigarePris(Prisregel tidigare, DateOnly nyStart)
    {
        if (nyStart == tidigare.GiltigFran)
            tidigare.Aktiv = false;
        else if (!tidigare.GiltigTill.HasValue || tidigare.GiltigTill.Value >= nyStart)
            tidigare.GiltigTill = nyStart.AddDays(-1);
    }

    public static bool PrisreglerOverlappar(Prisregel a, Prisregel b) =>
        a.ArtikelID == b.ArtikelID && a.Prisenhet == b.Prisenhet &&
        a.Periodkod == b.Periodkod &&
        a.GiltigFran <= (b.GiltigTill ?? DateOnly.MaxValue) &&
        b.GiltigFran <= (a.GiltigTill ?? DateOnly.MaxValue) &&
        IntervallOverlappar(a.MinAntal, a.MaxAntal, b.MinAntal, b.MaxAntal) &&
        IntervallOverlappar(a.VeckaFran, a.VeckaTill, b.VeckaFran, b.VeckaTill) &&
        IntervallOverlappar(a.VeckodagFran, a.VeckodagTill, b.VeckodagFran, b.VeckodagTill);

    private static bool IntervallOverlappar(int? franA, int? tillA, int? franB, int? tillB) =>
        (franA ?? int.MinValue) <= (tillB ?? int.MaxValue) &&
        (franB ?? int.MinValue) <= (tillA ?? int.MaxValue);
}

public sealed record AdministrationsPrisDTO
{
    public int PrisregelID { get; init; }
    public int ArtikelID { get; init; }
    public string Artikelkod { get; init; } = "";
    public string Benamning { get; init; } = "";
    public string Kategori { get; init; } = "";
    public decimal Belopp { get; init; }
    public string Prisenhet { get; init; } = "";
    public DateOnly GiltigFran { get; init; }
    public DateOnly? GiltigTill { get; init; }
    public string Villkor { get; init; } = "";
    public string? Beskrivning { get; init; }
    public bool Aktiv { get; init; }
    public byte[] RowVersion { get; init; } = Array.Empty<byte>();
}

public sealed record AdministrationsArtikelDTO(
    int ArtikelID, string Artikelkod, string Benamning, string Kategori,
    decimal MomsProcent, bool Aktiv, byte[] RowVersion);

public sealed record AdministrationsRollDTO(int RollID, string Namn);

public sealed record AdministrationsAnvandareDTO(
    int AnvandareID, string Anvandarnamn, string Namn, string Roll,
    bool Aktiv, DateTime SkapadDatum);
