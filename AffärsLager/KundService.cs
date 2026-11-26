using AffärsLager.DTO;
using DataLager;
using EntitetsLager.Database;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

// DTO för kunddata
public record KundDTO
{
    public int KundID { get; init; }
    public string Kundnummer { get; init; } = string.Empty;
    public string Kundtyp { get; init; } = string.Empty;
    public string NamnEllerForetagsnamn { get; init; } = string.Empty;
    public string? Organisationsnummer { get; init; }
    public string? Kontaktperson { get; init; }
    public string Epost { get; init; } = string.Empty;
    public string Telefonnummer { get; init; } = string.Empty;
    public string Adress { get; init; } = string.Empty;
    public decimal Kreditgrans { get; init; }
    public string Kundstatus { get; init; } = string.Empty;
    public decimal RabattProcent { get; init; }
    public string Kommentar { get; init; } = string.Empty;
    public string Fornamn { get; init; } = string.Empty;
    public string Efternamn { get; init; } = string.Empty;
    public string Gatuadress { get; init; } = string.Empty;
    public string Postnummer { get; init; } = string.Empty;
    public string Ort { get; init; } = string.Empty;
    public byte[] RowVersion { get; init; } = Array.Empty<byte>();
}

public class KundService
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;

    private readonly InloggadAnvandare? _inloggadAnvandare;

    public KundService(
        IDbContextFactory<SkiCenterDbContext> contextFactory,
        InloggadAnvandare? anvandare = null)
    {
        _contextFactory = contextFactory;
        _inloggadAnvandare = anvandare;
    }

    private async Task<bool> HarBehorighetAsync(
        SkiCenterDbContext context,
        Behorighet behorighet)
    {
        if (_inloggadAnvandare == null || _inloggadAnvandare.AnvandareID <= 0)
            return false;

        string? roll = await context.Anvandares.AsNoTracking()
            .Where(a => a.AnvandareID == _inloggadAnvandare.AnvandareID && a.Aktiv)
            .Select(a => a.Roll.Namn)
            .SingleOrDefaultAsync();

        return BehorighetsRegler.HarBehorighet(roll, behorighet);
    }

    public async Task<List<KundDTO>> HämtaKunderAsync(
        string? sökord = null)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        if (!await HarBehorighetAsync(context, Behorighet.LasaKunder))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet att läsa kunduppgifter.");
        }

        var query = context.Kunds
            .Include(k => k.Privatkund)
            .Include(k => k.Foretagskund)
            .Include(k => k.Kundrabatts)
            .AsNoTracking()
            .Where(k => k.Aktiv);

        if (!string.IsNullOrWhiteSpace(sökord))
        {
            sökord = sökord.Trim().ToLower();

            string telefonSökord = sökord
                .Replace(" ", "")
                .Replace("-", "")
                .Replace("(", "")
                .Replace(")", "");

            query = query.Where(k =>
                k.Kundnummer.ToLower().Contains(sökord) ||

                (k.Privatkund != null &&
                    (k.Privatkund.Fornamn + " " +
                     k.Privatkund.Efternamn)
                    .ToLower()
                    .Contains(sökord)) ||

                (k.Foretagskund != null &&
                    (k.Foretagskund.Foretagsnamn
                        .ToLower()
                        .Contains(sökord) ||
                     k.Foretagskund.Organisationsnummer
                        .Contains(sökord))) ||

                (telefonSökord != "" &&
                 k.Telefonnummer != null &&
                 k.Telefonnummer
                     .Replace(" ", "")
                     .Replace("-", "")
                     .Replace("(", "")
                     .Replace(")", "")
                     .Contains(telefonSökord)) ||

                (k.Epost != null &&
                 k.Epost.ToLower().Contains(sökord)));
        }

        var kunder = await query.ToListAsync();

        var resultat = new List<KundDTO>();

        DateTime nuUtc = DateTime.UtcNow;
        DateOnly idag = DateOnly.FromDateTime(nuUtc);

        foreach (var k in kunder)
        {
            decimal rabattProcent;

            if (k.Kundtyp == "P")
            {
                // PB-037:
                // Privatkundens 8 % rabatt beräknas utifrån
                // kundens senaste slutförda bokning.
                rabattProcent =
                    await LogiRabattRegler
                        .HamtaPrivatkundsrabattAsync(
                            context,
                            k.KundID,
                            nuUtc);
            }
            else
            {
                // Företagskund använder sin aktuella
                // avtalade rabatt.
                var aktuellRabatt =
                    k.Kundrabatts
                        .Where(r =>
                            r.Aktiv &&
                            r.GiltigFran <= idag &&
                            (!r.GiltigTill.HasValue ||
                             r.GiltigTill.Value >= idag))
                        .OrderByDescending(r =>
                            r.SkapadDatum)
                        .FirstOrDefault();

                rabattProcent =
                    aktuellRabatt?.RabattProcent ?? 0m;
            }

            resultat.Add(new KundDTO
            {
                KundID = k.KundID,
                RowVersion = k.RowVersion.ToArray(),

                Fornamn =
                    k.Privatkund?.Fornamn
                    ?? string.Empty,

                Efternamn =
                    k.Privatkund?.Efternamn
                    ?? string.Empty,

                Gatuadress =
                    k.Adress
                    ?? string.Empty,

                Postnummer =
                    k.Postnummer
                    ?? string.Empty,

                Ort =
                    k.Ort
                    ?? string.Empty,

                Kundnummer =
                    k.Kundnummer,

                Kundtyp =
                    k.Kundtyp == "P"
                        ? "Privatkund"
                        : "Företagskund",

                NamnEllerForetagsnamn =
                    k.Kundtyp == "P"
                        ? $"{k.Privatkund?.Fornamn} " +
                          $"{k.Privatkund?.Efternamn}".Trim()
                        : k.Foretagskund?.Foretagsnamn
                          ?? string.Empty,

                Organisationsnummer =
                    k.Foretagskund?.Organisationsnummer,

                Kontaktperson =
                    k.Foretagskund?.Kontaktperson,

                Epost =
                    k.Epost
                    ?? string.Empty,

                Telefonnummer =
                    k.Telefonnummer
                    ?? string.Empty,

                Adress =
                    $"{k.Adress}, {k.Postnummer} {k.Ort}",

                Kreditgrans =
                    k.Kundtyp == "P"
                        ? k.Privatkund?.Kreditgrans ?? 12000m
                        : k.Foretagskund?.Kreditgrans ?? 0m,

                Kundstatus =
                    k.Kundtyp == "F"
                        ? k.Foretagskund?.Kundstatus ==
                          "EJ_GODKAND"
                            ? "Ej godkänd"
                            : k.Foretagskund?.Kundstatus
                              ?? "Ej godkänd"
                        : "Aktiv",

                RabattProcent =
                    rabattProcent,

                Kommentar =
                    k.Kommentar
                    ?? string.Empty
            });
        }

        return resultat;
    }

    public async Task<(bool Lyckades, string Meddelande)>
        RegistreraPrivatkundAsync(
            string förnamn,
            string efternamn,
            string adress,
            string postnummer,
            string ort,
            string telefon,
            string epost)
    {
        if (string.IsNullOrWhiteSpace(förnamn) ||
            string.IsNullOrWhiteSpace(efternamn))
        {
            return (
                false,
                "Förnamn och efternamn måste anges.");
        }

        if (string.IsNullOrWhiteSpace(epost) ||
            !epost.Contains("@"))
        {
            return (
                false,
                "En giltig e-postadress måste anges.");
        }

        try
        {
            await using var context =
                await _contextFactory.CreateDbContextAsync();

            if (!await HarBehorighetAsync(context, Behorighet.HanteraKunder))
                return (false, "Du saknar behörighet att registrera eller ändra kunder.");


            string nyttKundnummer =
                await GenereraKundnummerAsync(
                    context,
                    "P");

            var kund = new Kund
            {
                Kundnummer = nyttKundnummer,
                Kundtyp = "P",
                Adress = adress.Trim(),
                Postnummer = postnummer.Trim(),
                Ort = ort.Trim(),
                Telefonnummer = telefon.Trim(),
                Epost = epost.Trim(),
                SkapadDatum = DateTime.UtcNow,
                Aktiv = true,

                Privatkund = new Privatkund
                {
                    Fornamn = förnamn.Trim(),
                    Efternamn = efternamn.Trim(),
                    Kreditgrans = 12000m
                }
            };

            context.Kunds.Add(kund);

            await context.SaveChangesAsync();

            return (
                true,
                $"Privatkund {nyttKundnummer} har registrerats!");
        }
        catch (Exception ex)
        {
            return (
                false,
                $"Fel vid sparande: " +
                $"{ex.InnerException?.Message ?? ex.Message}");
        }
    }

    // Registrerar en ny företagskund
    public async Task<(bool Lyckades, string Meddelande)>
        RegistreraForetagskundAsync(
            string företagsnamn,
            string orgNr,
            string kontaktperson,
            string adress,
            string postnummer,
            string ort,
            string telefon,
            string epost,
            decimal kreditgräns,
            decimal rabattProcent,
            string rabattTyp = "AVTAL")
    {
        if (string.IsNullOrWhiteSpace(företagsnamn))
        {
            return (
                false,
                "Företagsnamn måste anges.");
        }

        if (string.IsNullOrWhiteSpace(orgNr))
        {
            return (
                false,
                "Organisationsnummer måste anges.");
        }

        try
        {
            await using var context =
                await _contextFactory.CreateDbContextAsync();

            if (!await HarBehorighetAsync(context, Behorighet.HanteraKunder))
                return (false, "Du saknar behörighet att registrera eller ändra kunder.");


            if ((kreditgräns != 0m || rabattProcent != 0m) &&
                !await HarBehorighetAsync(context, Behorighet.HanteraForetagsvillkor))
                return (false, "Du saknar behörighet att ange företagets kreditgräns eller rabatt.");

            bool finnsOrgNr =
                await context.Foretagskunds.AnyAsync(
                    f =>
                        f.Organisationsnummer ==
                        orgNr.Trim());

            if (finnsOrgNr)
            {
                return (
                    false,
                    "Det finns redan en företagskund " +
                    "med detta organisationsnummer.");
            }

            var anställd =
                await context.Anvandares
                    .FirstOrDefaultAsync(
                        a => a.AnvandareID == _inloggadAnvandare!.AnvandareID && a.Aktiv);

            string nyttKundnummer =
                await GenereraKundnummerAsync(
                    context,
                    "F");

            var kund = new Kund
            {
                Kundnummer = nyttKundnummer,
                Kundtyp = "F",
                Adress = adress.Trim(),
                Postnummer = postnummer.Trim(),
                Ort = ort.Trim(),
                Telefonnummer = telefon.Trim(),
                Epost = epost.Trim(),
                SkapadDatum = DateTime.UtcNow,
                Aktiv = true,

                Foretagskund = new Foretagskund
                {
                    Foretagsnamn = företagsnamn.Trim(),
                    Organisationsnummer = orgNr.Trim(),
                    Kontaktperson = kontaktperson.Trim(),
                    Kreditgrans = kreditgräns,
                    Kundstatus = "EJ_GODKAND"
                }
            };

            // PB-037:
            // Företagskund kan ha en egen avtalad rabatt.
            if (rabattProcent > 0m)
            {
                string giltigRabattTyp =
                    rabattTyp?.Trim() switch
                    {
                        "Kampanj" or "KAMPANJ"
                            => "MANUELL",

                        _ => "FORETAGSAVTAL"
                    };

                kund.Kundrabatts.Add(
                    new Kundrabatt
                    {
                        RabattProcent =
                            rabattProcent,

                        RabattTyp =
                            giltigRabattTyp,

                        Orsak =
                            $"Företagsavtal ({rabattTyp}) " +
                            "vid registrering",

                        GiltigFran =
                            DateOnly.FromDateTime(
                                DateTime.UtcNow),

                        GiltigTill =
                            DateOnly.FromDateTime(
                                DateTime.UtcNow
                                    .AddYears(1)),

                        Aktiv = true,

                        SkapadDatum =
                            DateTime.UtcNow,

                        GodkandAvAnvandareID =
                            anställd?.AnvandareID
                    });
            }

            context.Kunds.Add(kund);

            await context.SaveChangesAsync();

            return (
                true,
                $"Företagskund {nyttKundnummer} " +
                "har registrerats (Status: Ej godkänd).");
        }
        catch (Exception ex)
        {
            return (
                false,
                $"Fel vid sparande: " +
                $"{ex.InnerException?.Message ?? ex.Message}");
        }
    }

    public async Task<(bool Lyckades, string Meddelande)>
        UppdateraKundKommentarAsync(
            int kundId,
            string kommentar)
    {
        try
        {
            await using var context =
                await _contextFactory.CreateDbContextAsync();

            if (!await HarBehorighetAsync(context, Behorighet.HanteraKunder))
                return (false, "Du saknar behörighet att registrera eller ändra kunder.");


            var kund =
                await context.Kunds
                    .FirstOrDefaultAsync(
                        k => k.KundID == kundId);

            if (kund == null)
            {
                return (
                    false,
                    "Kunden kunde inte hittas.");
            }

            kund.Kommentar =
                kommentar?.Trim()
                ?? string.Empty;

            await context.SaveChangesAsync();

            return (
                true,
                "Kommentaren har sparats för kunden!");
        }
        catch (Exception ex)
        {
            return (
                false,
                $"Fel vid sparande av kommentar: " +
                $"{ex.InnerException?.Message ?? ex.Message}");
        }
    }

    private async Task<string> GenereraKundnummerAsync(
        SkiCenterDbContext context,
        string prefix)
    {
        int antal =
            await context.Kunds.CountAsync();

        return $"{prefix}{10001 + antal}";
    }

    // PB-007: Uppdaterar en befintlig kund
    // utan att ändra kundnumret.
    public async Task<(bool Lyckades, string Meddelande)>
        UppdateraKundAsync(
            int kundId,
            int anvandareId,
            string fornamn,
            string efternamn,
            string foretagsnamn,
            string organisationsnummer,
            string kontaktperson,
            string adress,
            string postnummer,
            string ort,
            string telefon,
            string epost,
            byte[] rowVersion)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        bool behorig =
            _inloggadAnvandare?.AnvandareID == anvandareId &&
            await HarBehorighetAsync(context, Behorighet.HanteraKunder);

        if (!behorig)
        {
            return (
                false,
                "Du saknar behörighet att ändra kunduppgifter.");
        }

        var kund =
            await context.Kunds
                .Include(k => k.Privatkund)
                .Include(k => k.Foretagskund)
                .SingleOrDefaultAsync(
                    k =>
                        k.KundID == kundId &&
                        k.Aktiv);

        if (kund == null)
        {
            return (
                false,
                "Kunden kunde inte hittas.");
        }

        if (rowVersion == null ||
            rowVersion.Length == 0)
        {
            return (
                false,
                "Kundens version saknas. " +
                "Sök fram och öppna kunden igen.");
        }

        // Avbryt om någon har sparat kunden
        // sedan uppgifterna hämtades.
        if (!kund.RowVersion.SequenceEqual(rowVersion))
        {
            return (
                false,
                "Kunden har ändrats av någon annan. " +
                "Sök fram och öppna kunden igen innan " +
                "du ändrar uppgifterna.");
        }

        fornamn = fornamn.Trim();
        efternamn = efternamn.Trim();
        foretagsnamn = foretagsnamn.Trim();
        organisationsnummer = organisationsnummer.Trim();
        kontaktperson = kontaktperson.Trim();
        adress = adress.Trim();
        postnummer = postnummer.Trim();
        ort = ort.Trim();
        telefon = telefon.Trim();
        epost = epost.Trim();

        if (adress.Length > 150 ||
            postnummer.Length > 10 ||
            ort.Length > 100 ||
            telefon.Length > 30 ||
            epost.Length > 254)
        {
            return (
                false,
                "Adress eller kontaktuppgifter är för långa.");
        }

        if (kund.Kundtyp == "P")
        {
            if (kund.Privatkund == null)
            {
                return (
                    false,
                    "Privatkundens uppgifter saknas.");
            }

            if (string.IsNullOrWhiteSpace(fornamn) ||
                string.IsNullOrWhiteSpace(efternamn))
            {
                return (
                    false,
                    "Förnamn och efternamn måste anges.");
            }

            if (fornamn.Length > 100 ||
                efternamn.Length > 100)
            {
                return (
                    false,
                    "Förnamn och efternamn får vara " +
                    "högst 100 tecken.");
            }

            if (string.IsNullOrWhiteSpace(epost) ||
                !epost.Contains("@"))
            {
                return (
                    false,
                    "En giltig e-postadress måste anges.");
            }

            kund.Privatkund.Fornamn =
                fornamn;

            kund.Privatkund.Efternamn =
                efternamn;
        }
        else if (kund.Kundtyp == "F")
        {
            if (kund.Foretagskund == null)
            {
                return (
                    false,
                    "Företagskundens uppgifter saknas.");
            }

            if (string.IsNullOrWhiteSpace(foretagsnamn) ||
                string.IsNullOrWhiteSpace(
                    organisationsnummer))
            {
                return (
                    false,
                    "Företagsnamn och organisationsnummer " +
                    "måste anges.");
            }

            if (foretagsnamn.Length > 200 ||
                organisationsnummer.Length > 20 ||
                kontaktperson.Length > 150)
            {
                return (
                    false,
                    "Företagsuppgifterna är för långa.");
            }

            bool organisationsnummerFinns =
                await context.Foretagskunds
                    .AnyAsync(
                        f =>
                            f.KundID != kundId &&
                            f.Organisationsnummer ==
                            organisationsnummer);

            if (organisationsnummerFinns)
            {
                return (
                    false,
                    "Organisationsnumret används redan " +
                    "av en annan kund.");
            }

            if (!string.IsNullOrWhiteSpace(epost) &&
                !epost.Contains("@"))
            {
                return (
                    false,
                    "Ange en giltig e-postadress " +
                    "eller lämna fältet tomt.");
            }

            kund.Foretagskund.Foretagsnamn =
                foretagsnamn;

            kund.Foretagskund.Organisationsnummer =
                organisationsnummer;

            kund.Foretagskund.Kontaktperson =
                kontaktperson;
        }
        else
        {
            return (
                false,
                "Kundtypen stöds inte.");
        }

        kund.Adress = adress;
        kund.Postnummer = postnummer;
        kund.Ort = ort;
        kund.Telefonnummer = telefon;
        kund.Epost = epost;

        // Även en namnändring ska uppdatera
        // huvudpostens RowVersion.
        context.Entry(kund)
            .Property(k => k.Adress)
            .IsModified = true;

        // Skyddar även mot ändringar mellan
        // versionskontrollen och sparningen.
        context.Entry(kund)
            .Property(k => k.RowVersion)
            .OriginalValue = rowVersion;

        try
        {
            await context.SaveChangesAsync();

            return (
                true,
                $"Kund {kund.Kundnummer} har uppdaterats.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Kunden har ändrats av någon annan. " +
                "Sök fram och öppna kunden igen innan " +
                "du ändrar uppgifterna.");
        }
        catch (DbUpdateException)
        {
            return (
                false,
                "Kunduppgifterna kunde inte sparas. " +
                "Kontrollera uppgifterna.");
        }
    }

    // PB-008:
    // Hämtar kundens bokningar och uthyrningar
    // utan att ändra posterna.
    public async Task<List<KundHistorikDTO>>
        HamtaKundHistorikAsync(
            int kundId)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        if (!await HarBehorighetAsync(context, Behorighet.LasaKunder))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet att läsa kunduppgifter.");
        }

        var bokningar =
            await context.Boknings
                .AsNoTracking()
                .Include(b => b.Bokningsrads)
                    .ThenInclude(r => r.Uthyrning)
                .Where(b =>
                    b.KundID == kundId)
                .ToListAsync();

        var historik =
            new List<KundHistorikDTO>();

        foreach (var bokning in bokningar)
        {
            var bokningsrader =
                bokning.Bokningsrads
                    .OrderBy(r =>
                        r.BokningsradID)
                    .Select(r =>
                        new KundHistorikRadDTO
                        {
                            Beskrivning =
                                r.Beskrivning,

                            Antal =
                                r.Antal,

                            Belopp =
                                r.Radbelopp,

                            Status =
                                r.Status
                        })
                    .ToList();

            historik.Add(
                new KundHistorikDTO
                {
                    PostID =
                        bokning.BokningID,

                    Typ =
                        "Bokning",

                    Bokningsnummer =
                        bokning.Bokningsnummer,

                    Datum =
                        bokning.SkapadDatum,

                    Status =
                        bokning.Bokningsstatus,

                    Beskrivning =
                        bokning.Kommentar
                        ?? string.Empty,

                    Rader =
                        bokningsrader
                });

            foreach (var rad in bokning.Bokningsrads)
            {
                var uthyrning =
                    rad.Uthyrning;

                if (uthyrning == null)
                {
                    continue;
                }

                historik.Add(
                    new KundHistorikDTO
                    {
                        PostID =
                            uthyrning.UthyrningID,

                        Typ =
                            "Uthyrning",

                        Bokningsnummer =
                            bokning.Bokningsnummer,

                        Datum =
                            uthyrning.FranDatumTid,

                        TillDatum =
                            uthyrning.TillDatumTid,

                        Status =
                            uthyrning.Status,

                        Beskrivning =
                            rad.Beskrivning,

                        Rader =
                            new List<KundHistorikRadDTO>
                            {
                                new KundHistorikRadDTO
                                {
                                    Beskrivning =
                                        rad.Beskrivning,

                                    Antal =
                                        rad.Antal,

                                    Belopp =
                                        rad.Radbelopp,

                                    Status =
                                        rad.Status
                                }
                            }
                    });
            }
        }

        return historik
            .OrderByDescending(h => h.Datum)
            .ThenBy(h => h.Typ)
            .ThenBy(h => h.PostID)
            .ToList();
    }
}