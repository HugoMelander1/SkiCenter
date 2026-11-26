using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

public sealed record UtlamningsvalDTO
{
    public int UthyrningID { get; init; }
    public int UtrustningsenhetID { get; init; }
    public string Visning { get; init; } = string.Empty;
    public string Kopplingsstatus { get; init; } = string.Empty;
    public string? Ekonomihantering { get; init; }
    public string Ekonomitext { get; init; } = string.Empty;
    public byte[] Uthyrningsversion { get; init; } = Array.Empty<byte>();
    public byte[] Radversion { get; init; } = Array.Empty<byte>();
    public bool KanLamnasUt { get; init; }
}

public sealed partial class UtrustningsService
{
    public async Task<List<UtlamningsvalDTO>> HamtaUtlamningsvalAsync(
        int enhetId)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        if (enhetId <= 0)
        {
            return new List<UtlamningsvalDTO>();
        }

        var kopplingar =
            await _repository.HamtaUtlamningsvalAsync(enhetId);

        return kopplingar.Select(k =>
        {
            var u = k.Uthyrning;
            var rad = u.Bokningsrad;
            var b = rad.Bokning;
            var kund = b.Kund;

            string namn = kund.Kundtyp == "P"
                ? $"{kund.Privatkund?.Fornamn} {kund.Privatkund?.Efternamn}".Trim()
                : kund.Foretagskund?.Foretagsnamn ?? kund.Kundnummer;

            decimal belopp = decimal.Round(
                rad.Radbelopp ??
                    (rad.Antal * rad.Enhetspris - rad.RabattBelopp),
                2,
                MidpointRounding.AwayFromZero);

            decimal betalt = b.Betalningsplan?.Betalningsposts
                .Where(p => p.Status == "BETALD")
                .Sum(p => p.Belopp) ?? 0m;

            bool fullbetald =
                b.Betalningsplan != null &&
                betalt >= b.Betalningsplan.Totalbelopp;

            string ekonomi = u.Ekonomihantering switch
            {
                "PA_RUMMET" =>
                    "På rummet – betalning hanteras på bokningen.",

                "DIREKTBETALD"
                    when u.Direktbetalningspost?.Status == "BETALD" =>
                    $"Direktbetald – betalningspost " +
                    $"{u.DirektbetalningspostID} är BETALD.",

                "DIREKTBETALD"
                    when u.Direktbetalningspost != null =>
                    $"Direktbetalningen har rättats: " +
                    $"{u.Direktbetalningspost.Status}. " +
                    "Hantera i betalningsvyn.",

                "DIREKTBETALD" when fullbetald =>
                    "Direktbetald – bokningen var redan fullbetald; " +
                    "ingen extra betalningspost skapades.",

                "DIREKTBETALD" =>
                    "Tidigare markerad direktbetald – kontrollera " +
                    "ändrade betalningar i betalningsvyn.",

                _ =>
                    "Ekonomihantering saknas. " +
                    "Välj alternativ före utlämning."
            };

            if (u.EkonomihanteringDatum.HasValue)
            {
                ekonomi +=
                    $" Registrerad " +
                    $"{u.EkonomihanteringDatum.Value.ToLocalTime():yyyy-MM-dd HH:mm} " +
                    $"av användare {u.EkonomihanteringAvID}.";
            }

            return new UtlamningsvalDTO
            {
                UthyrningID = u.UthyrningID,
                UtrustningsenhetID = enhetId,

                Visning =
                    $"{b.Bokningsnummer} | {namn} | " +
                    $"{u.FranDatumTid:yyyy-MM-dd HH:mm} – " +
                    $"{u.TillDatumTid:yyyy-MM-dd HH:mm} | " +
                    $"{belopp:N2} kr | {k.Status}",

                Kopplingsstatus = k.Status,
                Ekonomihantering = u.Ekonomihantering,
                Ekonomitext = ekonomi,
                Uthyrningsversion = u.RowVersion.ToArray(),
                Radversion = rad.RowVersion.ToArray(),

                KanLamnasUt =
                    k.Status == "RESERVERAD" &&
                    u.Status == "RESERVERAD" &&
                    !k.UtlamnadDatumTid.HasValue &&
                    !k.AterlamnadDatumTid.HasValue &&
                    u.Ekonomihantering == null &&
                    (b.Bokningsstatus == "BEKRAFTAD" ||
                     b.Bokningsstatus == "INCHECKAD")
            };
        }).ToList();
    }

    public async Task<string> LamnaUtMedEkonomiAsync(
        UtlamningsvalDTO vald,
        string ekonomihantering,
        bool betalningBekraftad,
        bool korkortUppvisat,
        int anvandareId,
        string? referens,
        Guid begaranId)
    {
        await KontrolleraUtrustningsbehorighetAsync(
            Behorighet.HanteraUtrustning,
            anvandareId);

        await KontrolleraUtrustningsbehorighetAsync(
            Behorighet.HanteraSkidshopBetalningar,
            anvandareId);

        ArgumentNullException.ThrowIfNull(vald);

        return await _repository.LamnaUtMedEkonomiAsync(
            vald.UthyrningID,
            vald.UtrustningsenhetID,
            vald.Uthyrningsversion,
            vald.Radversion,
            ekonomihantering,
            betalningBekraftad,
            korkortUppvisat,
            anvandareId,
            referens,
            begaranId);
    }
}