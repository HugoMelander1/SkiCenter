using AffärsLager.DTO;
using DataLager;
using EntitetsLager.Database;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

// Används för att välja bland aktiva skidlärare.
public sealed record SkidlarareDTO(int SkidlarareID, string Namn);

// Används för att visa grupptillfällen i skidskolevyn.
public sealed record SkidskoletillfalleDTO
{
    public byte[] RowVersion { get; init; } = Array.Empty<byte>();
    public int AntalDeltagare { get; init; }
    public int LedigaPlatser =>
        Math.Max(0, MaxDeltagare - AntalDeltagare);
    public int SkidskoletillfalleID { get; init; }

    public DateTime StartDatumTid { get; init; }

    public DateTime SlutDatumTid { get; init; }

    public string Niva { get; init; } = string.Empty;

    public byte MaxDeltagare { get; init; }

    public string Status { get; init; } = string.Empty;

    public int SkidlarareID { get; init; }

    public string Lararnamn { get; init; } = string.Empty;

    public int ArtikelID { get; init; }

    public string Artikelnamn { get; init; } = string.Empty;

    public string Pass => StartDatumTid.TimeOfDay == TimeSpan.FromHours(8)
        ? "FM"
        : StartDatumTid.TimeOfDay == TimeSpan.FromHours(13)
            ? "EM"
            : StartDatumTid.ToString("HH:mm");

    public string NivaNamn => Niva switch
    {
        "GRON" => "Grön",
        "BLA" => "Blå",
        "ROD" => "Röd",
        "SVART" => "Svart",
        _ => Niva
    };
}

public sealed class SkidskoleService
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;
    private readonly InloggadAnvandare? _inloggadAnvandare;

    public SkidskoleService(
        IDbContextFactory<SkiCenterDbContext> contextFactory,
        InloggadAnvandare? anvandare = null)
    {
        _contextFactory = contextFactory;
        _inloggadAnvandare = anvandare;
    }

    private async Task<bool> HarSkidskolebehorighetAsync(
        SkiCenterDbContext context,
        int? anvandareId = null)
    {
        if (_inloggadAnvandare == null ||
            _inloggadAnvandare.AnvandareID <= 0 ||
            (anvandareId.HasValue &&
             anvandareId.Value != _inloggadAnvandare.AnvandareID))
        {
            return false;
        }

        string? roll = await context.Anvandares
            .AsNoTracking()
            .Where(a =>
                a.AnvandareID == _inloggadAnvandare.AnvandareID &&
                a.Aktiv)
            .Select(a => a.Roll.Namn)
            .SingleOrDefaultAsync();

        return BehorighetsRegler.HarBehorighet(
            roll, Behorighet.HanteraSkidskola);
    }

    private async Task KravSkidskolebehorighetAsync(
        SkiCenterDbContext context)
    {
        if (!await HarSkidskolebehorighetAsync(context))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet att hantera skidskola och privatlektioner.");
        }
    }

    // Hämtar aktiva skidlärare till lärarvalet i formuläret.
    public async Task<List<SkidlarareDTO>> HamtaAktivaLarareAsync()
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravSkidskolebehorighetAsync(context);

        return await context.Skidlarares
            .AsNoTracking()
            .Where(l => l.Aktiv)
            .OrderBy(l => l.Namn)
            .ThenBy(l => l.SkidlarareID)
            .Select(l => new SkidlarareDTO(
                l.SkidlarareID,
                l.Namn))
            .ToListAsync();
    }

    // Hämtar grupptillfällen, med möjlighet att filtrera på en dag.
    public async Task<List<SkidskoletillfalleDTO>> HamtaGrupptillfallenAsync(
        DateTime? datum = null)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravSkidskolebehorighetAsync(context);

        var query = context.Skidskoletillfalles
            .AsNoTracking()
            .Where(t => t.Typ == "GRUPP");

        if (datum.HasValue)
        {
            DateTime fran = datum.Value.Date;
            DateTime till = fran.AddDays(1);

            query = query.Where(t =>
                t.StartDatumTid >= fran &&
                t.StartDatumTid < till);
        }

        return await query
            .OrderBy(t => t.StartDatumTid)
            .ThenBy(t => t.Niva)
            .ThenBy(t => t.SkidskoletillfalleID)
            .Select(t => new SkidskoletillfalleDTO
            {
                SkidskoletillfalleID = t.SkidskoletillfalleID,
                StartDatumTid = t.StartDatumTid,
                SlutDatumTid = t.SlutDatumTid,
                Niva = t.Niva,
                MaxDeltagare = t.MaxDeltagare,
                Status = t.Status,
                SkidlarareID = t.SkidlarareID,
                Lararnamn = t.Skidlarare.Namn,
                ArtikelID = t.ArtikelID,
                Artikelnamn = t.Artikel.Benamning,
                RowVersion = t.RowVersion,
                AntalDeltagare = t.Skidskoledeltagandes.Count(d =>
                    d.Status != "AVBOKAD" &&
                    d.Bokningsrad.Status != "AVBOKAD" &&
                    d.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD")
            })
            .ToListAsync();
    }

    // PB-029 och del av PB-030: Skapa ett gruppass med lärare och konfliktkontroll.
    public async Task<(bool Lyckades, string Meddelande)> SkapaGrupptillfalleAsync(
        DateTime datum,
        string pass,
        string niva,
        int skidlarareId)
    {
        pass = (pass ?? string.Empty).Trim().ToUpperInvariant();
        niva = NormaliseraNiva(niva);

        if (pass != "FM" && pass != "EM")
        {
            return (false, "Välj FM eller EM.");
        }

        if (niva != "GRON" &&
            niva != "BLA" &&
            niva != "ROD" &&
            niva != "SVART")
        {
            return (false, "Välj Grön, Blå, Röd eller Svart.");
        }

        if (skidlarareId <= 0)
        {
            return (false, "Välj en skidlärare.");
        }

        // Tiderna lagras som lokala verksamhetstider, utan konvertering till UTC.
        DateTime dag = DateTime.SpecifyKind(
            datum.Date,
            DateTimeKind.Unspecified);

        DateTime start = dag.AddHours(pass == "FM" ? 8 : 13);
        DateTime slut = dag.AddHours(pass == "FM" ? 12 : 17);

        // Tillfällen får inte skapas med en starttid som redan passerat.
        if (start <= DateTime.Now)
        {
            return (
                false,
                "Tillfällets starttid måste ligga i framtiden.");
        }


        string artikelkod = "SKID_" + niva;

        await using var strategyContext =
            await _contextFactory.CreateDbContextAsync();

        var strategy = strategyContext.Database.CreateExecutionStrategy();

        try
        {
            return await strategy.ExecuteAsync<
                (bool Lyckades, string Meddelande)>(async () =>
                {
                    await using var context =
                        await _contextFactory.CreateDbContextAsync();

                    // Konfliktkontroller och sparning ingår i samma serialiserbara transaktion.
                    await using var transaction =
                        await context.Database.BeginTransactionAsync(
                            IsolationLevel.Serializable);

                    if (!await HarSkidskolebehorighetAsync(context))
                    {
                        return (false, "Du saknar behörighet att hantera skidskola och privatlektioner.");
                    }

                    bool aktivLarare = await context.Skidlarares.AnyAsync(l =>
                        l.SkidlarareID == skidlarareId &&
                        l.Aktiv);

                    if (!aktivLarare)
                    {
                        return (
                            false,
                            "Skidläraren finns inte eller är inaktiv.");
                    }

                    var artikel = await context.Artikels
                        .SingleOrDefaultAsync(a =>
                            a.Artikelkod == artikelkod &&
                            a.Kategori == "SKIDSKOLA" &&
                            a.Aktiv);

                    if (artikel == null)
                    {
                        return (
                            false,
                            $"En aktiv skidskoleartikel med kod {artikelkod} saknas.");
                    }

                    // Kontrollera alla lektionstyper, även privatlektioner.
                    bool lararkonflikt = await context.Skidskoletillfalles
                        .AnyAsync(t =>
                            t.SkidlarareID == skidlarareId &&
                            t.Status != "INSTALLD" &&
                            t.StartDatumTid < slut &&
                            t.SlutDatumTid > start);

                    if (lararkonflikt)
                    {
                        return (
                            false,
                            "Skidläraren är redan tilldelad ett överlappande pass.");
                    }

                    // Endast en grupp per nivå under samma tidsperiod.
                    bool gruppkonflikt = await context.Skidskoletillfalles
                        .AnyAsync(t =>
                            t.Typ == "GRUPP" &&
                            t.Niva == niva &&
                            t.Status != "INSTALLD" &&
                            t.StartDatumTid < slut &&
                            t.SlutDatumTid > start);

                    if (gruppkonflikt)
                    {
                        return (
                            false,
                            "Det finns redan en grupp på den nivån under det valda passet.");
                    }

                    context.Skidskoletillfalles.Add(new Skidskoletillfalle
                    {
                        SkidlarareID = skidlarareId,
                        ArtikelID = artikel.ArtikelID,
                        StartDatumTid = start,
                        SlutDatumTid = slut,
                        Typ = "GRUPP",
                        Niva = niva,
                        MaxDeltagare = 10,
                        Status = "PLANERAD"
                    });

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return (
                        true,
                        $"Skidskoletillfälle har skapats för {dag:yyyy-MM-dd}, {pass}, nivå {niva}.");
                });
        }
        catch (SqlException exception)
            when (exception.Number == 1205 || exception.Number == 1222)
        {
            return (
                false,
                "En annan sparning pågår. Uppdatera listan och försök igen.");
        }
        catch (DbUpdateException)
        {
            return (
                false,
                "Tillfället kunde inte sparas. Kontrollera uppgifterna och försök igen.");
        }
    }

    // Omvandlar visningsnamn till de nivåvärden databasen tillåter.
    private static string NormaliseraNiva(string? niva)
    {
        return (niva ?? string.Empty)
            .Trim()
            .ToUpperInvariant()
            .Replace("Ö", "O")
            .Replace("Å", "A")
            .Replace("Ä", "A");
    }
    // Återanvänder kundsökningen från kundhanteringen.
    public async Task<List<KundDTO>> HamtaKunderAsync(string? sokord = null)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravSkidskolebehorighetAsync(context);

        return await new KundService(_contextFactory, _inloggadAnvandare)
            .HämtaKunderAsync(sokord);
    }

    // PB-030: Byter lärare efter kontroll av tillgänglighet och tillfällets version.
    public async Task<(bool Lyckades, string Meddelande)> TilldelaLarareAsync(
        int tillfalleId,
        int skidlarareId,
        byte[] rowVersion)
    {
        if (tillfalleId <= 0 || skidlarareId <= 0)
        {
            return (false, "Välj ett tillfälle och en skidlärare.");
        }

        if (rowVersion == null || rowVersion.Length == 0)
        {
            return (
                false,
                "Tillfällets version saknas. Uppdatera listan och välj tillfället igen.");
        }

        await using var strategyContext =
            await _contextFactory.CreateDbContextAsync();

        var strategy = strategyContext.Database.CreateExecutionStrategy();

        try
        {
            return await strategy.ExecuteAsync<
                (bool Lyckades, string Meddelande)>(async () =>
                {
                    await using var context =
                    await _contextFactory.CreateDbContextAsync();

                    await using var transaction =
                    await context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);

                    if (!await HarSkidskolebehorighetAsync(context))
                    {
                        return (false, "Du saknar behörighet att hantera skidskola och privatlektioner.");
                    }

                    var tillfalle = await context.Skidskoletillfalles
                    .SingleOrDefaultAsync(t =>
                        t.SkidskoletillfalleID == tillfalleId);

                    if (tillfalle == null)
                    {
                        return (
                        false,
                        "Tillfället kunde inte hittas. Uppdatera listan.");
                    }

                    if (!tillfalle.RowVersion.SequenceEqual(rowVersion))
                    {
                        return (
                        false,
                        "Tillfället har ändrats av någon annan. Uppdatera listan och välj tillfället igen.");
                    }

                    if (tillfalle.Status == "INSTALLD")
                    {
                        return (
                        false,
                        "Ett inställt tillfälle kan inte tilldelas en lärare.");
                    }

                    var larare = await context.Skidlarares
                    .SingleOrDefaultAsync(l =>
                        l.SkidlarareID == skidlarareId &&
                        l.Aktiv);

                    if (larare == null)
                    {
                        return (
                        false,
                        "Skidläraren finns inte eller är inaktiv.");
                    }

                    if (tillfalle.SkidlarareID == skidlarareId)
                    {
                        return (
                        true,
                        "Skidläraren är redan tilldelad detta tillfälle.");
                    }

                    // Alla lektionstyper räknas, men inte tillfället som ändras eller inställda pass.
                    bool konflikt = await context.Skidskoletillfalles
                    .AnyAsync(t =>
                        t.SkidskoletillfalleID != tillfalleId &&
                        t.SkidlarareID == skidlarareId &&
                        t.Status != "INSTALLD" &&
                        t.StartDatumTid < tillfalle.SlutDatumTid &&
                        t.SlutDatumTid > tillfalle.StartDatumTid);

                    if (konflikt)
                    {
                        return (
                        false,
                        "Skidläraren är redan tilldelad ett överlappande pass.");
                    }

                    tillfalle.SkidlarareID = skidlarareId;

                    context.Entry(tillfalle)
                    .Property(t => t.RowVersion)
                    .OriginalValue = rowVersion;

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return (
                    true,
                    $"{larare.Namn} har tilldelats tillfället.");
                });
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Tillfället har ändrats av någon annan. Uppdatera listan och välj tillfället igen.");
        }
        catch (SqlException exception)
            when (exception.Number == 1205 || exception.Number == 1222)
        {
            return (
                false,
                "En annan sparning pågår. Uppdatera listan och försök igen.");
        }
        catch (DbUpdateException)
        {
            return (
                false,
                "Läraren kunde inte tilldelas. Uppdatera listan och försök igen.");
        }
    }
    // PB-031: Skapar en individuell skidskolebokning för en befintlig kund.
    public async Task<(bool Lyckades, string Meddelande, string Bokningsnummer)>
        BokaDeltagareAsync(
            int tillfalleId,
            int kundId,
            int anvandareId,
            string fornamn,
            string efternamn,
            DateTime? fodelsedatum,
            string niva,
            int? befintligBokningId = null)
    {
        fornamn = (fornamn ?? string.Empty).Trim();
        efternamn = (efternamn ?? string.Empty).Trim();
        niva = NormaliseraNiva(niva);

        if (tillfalleId <= 0 || kundId <= 0 || anvandareId <= 0)
        {
            return (
                false,
                "Välj tillfälle och kund. En inloggad användare krävs.",
                "");
        }

        if (befintligBokningId.HasValue &&
            befintligBokningId.Value <= 0)
        {
            return (false, "Välj en giltig bokning.", "");
        }

        if (string.IsNullOrWhiteSpace(fornamn) ||
            string.IsNullOrWhiteSpace(efternamn) ||
            fornamn.Length > 100 ||
            efternamn.Length > 100)
        {
            return (
                false,
                "Ange deltagarens förnamn och efternamn, högst 100 tecken vardera.",
                "");
        }

        if (niva != "GRON" &&
            niva != "BLA" &&
            niva != "ROD" &&
            niva != "SVART")
        {
            return (false, "Välj deltagarens nivå.", "");
        }

        DateOnly? fodd = fodelsedatum.HasValue
            ? DateOnly.FromDateTime(fodelsedatum.Value)
            : null;

        if (fodd.HasValue &&
            fodd.Value > DateOnly.FromDateTime(DateTime.Today))
        {
            return (false, "Födelsedatum får inte ligga i framtiden.", "");
        }

        await using var strategyContext =
            await _contextFactory.CreateDbContextAsync();

        var strategy = strategyContext.Database.CreateExecutionStrategy();

        try
        {
            return await strategy.ExecuteAsync<
                (bool Lyckades, string Meddelande, string Bokningsnummer)>(
                async () =>
                {
                    await using var context =
                        await _contextFactory.CreateDbContextAsync();

                    await using var transaction =
                        await context.Database.BeginTransactionAsync(
                            IsolationLevel.Serializable);

                    if (!await HarSkidskolebehorighetAsync(context, anvandareId))
                    {
                        return (false, "Du saknar behörighet att hantera skidskola och privatlektioner.", "");
                    }

                    var tillfalle = await context.Skidskoletillfalles
                        .Include(t => t.Artikel)
                        .SingleOrDefaultAsync(t =>
                            t.SkidskoletillfalleID == tillfalleId);

                    if (tillfalle == null || tillfalle.Typ != "GRUPP")
                    {
                        return (false, "Grupptillfället kunde inte hittas.", "");
                    }

                    // En deltagare får inte bokas på en lektion som redan börjat.
                    if (tillfalle.StartDatumTid <= DateTime.Now)
                    {
                        return (
                            false,
                            "Lektionen har redan börjat eller passerat. Välj ett framtida tillfälle.",
                            "");
                    }

                    if (tillfalle.Status != "PLANERAD" &&
                        tillfalle.Status != "FULLBOKAD")
                    {
                        return (false, "Tillfället är inte öppet för bokning.", "");
                    }

                    if (tillfalle.Niva != niva)
                    {
                        return (
                            false,
                            "Deltagarens nivå måste motsvara tillfällets nivå.",
                            "");
                    }

                    if (!tillfalle.Artikel.Aktiv ||
                        tillfalle.Artikel.Kategori != "SKIDSKOLA")
                    {
                        return (
                            false,
                            "Tillfällets skidskoleartikel är inte aktiv.",
                            "");
                    }

                    bool aktivKund = await context.Kunds.AnyAsync(k =>
                        k.KundID == kundId && k.Aktiv);

                    if (!aktivKund)
                    {
                        return (false, "Kunden finns inte eller är inaktiv.", "");
                    }

                    bool aktivAnvandare = await context.Anvandares.AnyAsync(a =>
                        a.AnvandareID == anvandareId && a.Aktiv);

                    if (!aktivAnvandare)
                    {
                        return (
                            false,
                            "Den inloggade användaren är inte aktiv.",
                            "");
                    }

                    Bokning? befintligBokning = null;

                    // PB-013: Kontrollera bokning och kund på nytt vid sparning.
                    if (befintligBokningId.HasValue)
                    {
                        befintligBokning = await context.Boknings
                            .Include(b => b.Betalningsplan)
                            .SingleOrDefaultAsync(b =>
                                b.BokningID == befintligBokningId.Value);

                        if (befintligBokning == null ||
                            befintligBokning.KundID != kundId)
                        {
                            return (
                                false,
                                "Bokningen hittades inte eller tillhör en annan kund.",
                                "");
                        }

                        if (befintligBokning.Bokningsstatus != "UTKAST" &&
                            befintligBokning.Bokningsstatus != "PRELIMINAR" &&
                            befintligBokning.Bokningsstatus != "BEKRAFTAD" &&
                            befintligBokning.Bokningsstatus != "INCHECKAD")
                        {
                            return (
                                false,
                                "Bokningen kan inte kompletteras i sin nuvarande status.",
                                "");
                        }

                        if (befintligBokning.Betalningsplan == null ||
                            befintligBokning.Betalningsplan.Status != "AKTIV")
                        {
                            return (
                                false,
                                "Bokningen måste ha en aktiv betalningsplan för att kompletteras.",
                                "");
                        }
                    }

                    // Även deltagit/uteblivit räknas. Avbokade poster upptar ingen plats.
                    int antal = await context.Skidskoledeltagandes.CountAsync(d =>
                        d.SkidskoletillfalleID == tillfalleId &&
                        d.Status != "AVBOKAD" &&
                        d.Bokningsrad.Status != "AVBOKAD" &&
                        d.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD");

                    int maxDeltagare = Math.Min(10, (int)tillfalle.MaxDeltagare);

                    if (antal >= maxDeltagare)
                    {
                        return (
                            false,
                            $"Gruppen är full. Högst {maxDeltagare} deltagare tillåts.",
                            "");
                    }

                    DateOnly lektionsdatum =
                        DateOnly.FromDateTime(tillfalle.StartDatumTid);

                    // Databasens veckodagar: måndag = 1 och söndag = 7.
                    int veckodag =
                        ((int)tillfalle.StartDatumTid.DayOfWeek + 6) % 7 + 1;

                    int vecka = System.Globalization.ISOWeek.GetWeekOfYear(
                        tillfalle.StartDatumTid);

                    var prisregler = await context.Prisregels
                        .Where(p =>
                            p.ArtikelID == tillfalle.ArtikelID &&
                            p.Aktiv &&
                            p.Prisenhet == "PERSON" &&
                            p.GiltigFran <= lektionsdatum &&
                            (!p.GiltigTill.HasValue ||
                                p.GiltigTill.Value >= lektionsdatum) &&
                            (!p.VeckodagFran.HasValue ||
                                p.VeckodagFran.Value <= veckodag) &&
                            (!p.VeckodagTill.HasValue ||
                                p.VeckodagTill.Value >= veckodag) &&
                            (!p.VeckaFran.HasValue ||
                                p.VeckaFran.Value <= vecka) &&
                            (!p.VeckaTill.HasValue ||
                                p.VeckaTill.Value >= vecka) &&
                            (!p.MinAntal.HasValue ||
                                p.MinAntal.Value <= 1) &&
                            (!p.MaxAntal.HasValue ||
                                p.MaxAntal.Value >= 1))
                        .ToListAsync();

                    if (prisregler.Count != 1)
                    {
                        return (
                            false,
                            "Exakt en giltig prisregel måste finnas för lektionens datum. Kontrollera prisregistret.",
                            "");
                    }

                    var prisregel = prisregler.Single();

                    var rabatter = await context.Kundrabatts
                        .Where(r =>
                            r.KundID == kundId &&
                            r.Aktiv &&
                            r.GiltigFran <= lektionsdatum &&
                            (!r.GiltigTill.HasValue ||
                                r.GiltigTill.Value >= lektionsdatum))
                        .Select(r => r.RabattProcent)
                        .ToListAsync();

                    if (rabatter.Count > 1)
                    {
                        return (
                            false,
                            "Flera kundrabatter är giltiga för lektionen. Kontrollera kundens rabattavtal.",
                            "");
                    }

                    decimal rabattProcent =
                        rabatter.Count == 0 ? 0m : rabatter[0];

                    if (rabattProcent < 0 || rabattProcent > 100)
                    {
                        return (
                            false,
                            "Kundens rabatt måste vara mellan 0 och 100 procent.",
                            "");
                    }

                    decimal rabattBelopp = decimal.Round(
                        prisregel.Belopp * rabattProcent / 100m,
                        2,
                        MidpointRounding.AwayFromZero);

                    decimal totalbelopp = prisregel.Belopp - rabattBelopp;
                    DateTime nu = DateTime.UtcNow;
                    Bokning bokning;

                    if (befintligBokning != null)
                    {
                        bokning = befintligBokning;

                        // PB-013: Behåll tidigare belopp, inklusive befintliga tillval.
                        bokning.Betalningsplan!.Totalbelopp += totalbelopp;
                        bokning.SenastAndradDatum = nu;

                        // Uppdatera bokningens version även om tidsstämpeln blir densamma.
                        context.Entry(bokning)
                            .Property(b => b.SenastAndradDatum)
                            .IsModified = true;
                    }
                    else
                    {
                        // Behåll B0001-formatet, men utgå från högsta nummer i stället för antal poster.
                        var bokningsnummerLista = await context.Boknings
                            .Select(b => b.Bokningsnummer)
                            .ToListAsync();

                        int senasteNummer = 0;

                        foreach (string nummer in bokningsnummerLista)
                        {
                            if (nummer.StartsWith(
                                    "B",
                                    StringComparison.OrdinalIgnoreCase) &&
                                int.TryParse(
                                    nummer.AsSpan(1),
                                    out int numerisktNummer))
                            {
                                senasteNummer = Math.Max(
                                    senasteNummer,
                                    numerisktNummer);
                            }
                        }

                        if (senasteNummer == int.MaxValue)
                        {
                            return (false, "Bokningsnummerserien är slut.", "");
                        }

                        string nyttNummer = $"B{senasteNummer + 1:D4}";

                        bokning = new Bokning
                        {
                            Bokningsnummer = nyttNummer,
                            KundID = kundId,
                            SkapadAvAnvandareID = anvandareId,
                            SkapadDatum = nu,
                            SenastAndradDatum = nu,
                            Bokningsstatus = "BEKRAFTAD",
                            Avbestallningsskydd = false,
                            Kommentar = "Individuell gruppskidskolebokning",
                            Betalningsplan = new Betalningsplan
                            {
                                Totalbelopp = totalbelopp,
                                SkapadDatum = nu,
                                Status = "AKTIV"
                            }
                        };

                        context.Boknings.Add(bokning);
                    }

                    var deltagare = new Deltagare
                    {
                        Fornamn = fornamn,
                        Efternamn = efternamn,
                        Fodelsedatum = fodd,
                        Bokning = bokning
                    };

                    var rad = new Bokningsrad
                    {
                        Bokning = bokning,
                        ArtikelID = tillfalle.ArtikelID,
                        PrisregelID = prisregel.PrisregelID,
                        Radtyp = "SKIDSKOLA",
                        Beskrivning =
                            $"Gruppskidskola {niva}, " +
                            $"{tillfalle.StartDatumTid:yyyy-MM-dd HH:mm} - " +
                            $"{fornamn} {efternamn}",
                        Antal = 1,
                        Enhetspris = prisregel.Belopp,
                        MomsProcent = tillfalle.Artikel.MomsProcent,
                        RabattProcent = rabattProcent,
                        RabattBelopp = rabattBelopp,
                        PrisRegistreratDatum = nu,
                        Status = "AKTIV"
                    };

                    bokning.Deltagares.Add(deltagare);
                    bokning.Bokningsrads.Add(rad);

                    context.Skidskoledeltagandes.Add(
                        new Skidskoledeltagande
                        {
                            SkidskoletillfalleID = tillfalleId,
                            Deltagare = deltagare,
                            Bokningsrad = rad,
                            Status = "BOKAD"
                        });

                    // Uppdatera huvudposten även före full grupp, så versionen följer deltagarändringen.
                    tillfalle.Status = antal + 1 >= maxDeltagare
                        ? "FULLBOKAD"
                        : "PLANERAD";

                    context.Entry(tillfalle)
                        .Property(t => t.Status)
                        .IsModified = true;

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return (
                        true,
                        $"{fornamn} {efternamn} har bokats. " +
                        $"Bokning {bokning.Bokningsnummer}, tillagd post {totalbelopp:N2} kr.",
                        bokning.Bokningsnummer);
                });
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Bokningen eller tillfället har ändrats. Uppdatera och försök igen.",
                "");
        }
        catch (SqlException exception)
            when (exception.Number == 1205 || exception.Number == 1222)
        {
            return (
                false,
                "En annan bokning pågår. Uppdatera listan och försök igen.",
                "");
        }
        catch (DbUpdateException)
        {
            return (
                false,
                "Deltagaren kunde inte bokas. Uppdatera listan och kontrollera uppgifterna.",
                "");
        }
    }

    // Hämtar aktuell deltagare och bokningsversion inför ombokning.
    public async Task<SkidskoleOmbokningDTO> HamtaOmbokningsunderlagAsync(
        int bokningId,
        int bokningsradId)
    {
        if (bokningId <= 0 || bokningsradId <= 0)
        {
            throw new ArgumentException(
                "Välj en bokning och en skidskolepost.");
        }

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravSkidskolebehorighetAsync(context);

        var rad = await context.Bokningsrads
            .AsNoTracking()
            .Include(r => r.Bokning)
                .ThenInclude(b => b.Kund)
            .Include(r => r.Bokning)
                .ThenInclude(b => b.Betalningsplan)
                    .ThenInclude(p => p!.Betalningsposts)
            .Include(r => r.Skidskoledeltagandes)
                .ThenInclude(d => d.Deltagare)
            .Include(r => r.Skidskoledeltagandes)
                .ThenInclude(d => d.Skidskoletillfalle)
            .SingleOrDefaultAsync(r =>
                r.BokningID == bokningId &&
                r.BokningsradID == bokningsradId &&
                r.Radtyp == "SKIDSKOLA");

        if (rad == null || rad.Status != "AKTIV")
        {
            throw new InvalidOperationException(
                "En aktiv skidskolepost kunde inte hittas.");
        }

        var bokning = rad.Bokning;

        if (bokning.Bokningsstatus != "UTKAST" &&
            bokning.Bokningsstatus != "PRELIMINAR" &&
            bokning.Bokningsstatus != "BEKRAFTAD" &&
            bokning.Bokningsstatus != "INCHECKAD")
        {
            throw new InvalidOperationException(
                "Deltagaren kan inte ombokas i bokningens nuvarande status.");
        }

        if (!bokning.Kund.Aktiv)
        {
            throw new InvalidOperationException(
                "Bokningens kund är inaktiv.");
        }

        var betalningsplan = bokning.Betalningsplan;

        if (betalningsplan == null ||
            betalningsplan.Status != "AKTIV")
        {
            throw new InvalidOperationException(
                "Bokningen måste ha en aktiv betalningsplan.");
        }

        if (betalningsplan.Betalningsposts.Any())
        {
            throw new InvalidOperationException(
                "Bokningen har betalningsposter. " +
                "Ombokning med betalningshantering stöds inte här ännu.");
        }

        if (rad.Skidskoledeltagandes.Count != 1)
        {
            throw new InvalidOperationException(
                "Ombokningen kräver exakt ett deltagande på bokningsraden.");
        }

        var deltagande = rad.Skidskoledeltagandes.Single();
        var tillfalle = deltagande.Skidskoletillfalle;
        var person = deltagande.Deltagare;

        if (deltagande.Status != "BOKAD" ||
            tillfalle.Typ != "GRUPP" ||
            tillfalle.StartDatumTid <= DateTime.Now ||
            (tillfalle.Status != "PLANERAD" &&
             tillfalle.Status != "FULLBOKAD"))
        {
            throw new InvalidOperationException(
                "Endast bokade deltagare på framtida, öppna grupptillfällen " +
                "kan ombokas här. Privatlektioner hanteras separat.");
        }

        if (person.BokningID != bokningId)
        {
            throw new InvalidOperationException(
                "Deltagarens kundkoppling stämmer inte med bokningen.");
        }

        return new SkidskoleOmbokningDTO
        {
            BokningID = bokning.BokningID,
            BokningsradID = rad.BokningsradID,
            KundID = bokning.KundID,
            DeltagareID = person.DeltagareID,
            NuvarandeTillfalleID = tillfalle.SkidskoletillfalleID,
            Bokningsnummer = bokning.Bokningsnummer,
            Deltagarnamn = $"{person.Fornamn} {person.Efternamn}",
            Niva = tillfalle.Niva,
            StartDatumTid = tillfalle.StartDatumTid,
            SlutDatumTid = tillfalle.SlutDatumTid,
            Radbelopp = rad.Radbelopp ??
                (rad.Antal * rad.Enhetspris - rad.RabattBelopp),
            RowVersion = rad.RowVersion.ToArray()
        };
    }

    // Visar lediga alternativ på deltagarens nuvarande nivå.
    public async Task<List<SkidskoletillfalleDTO>>
        HamtaOmbokningsalternativAsync(
            int bokningId,
            int bokningsradId)
    {
        var underlag = await HamtaOmbokningsunderlagAsync(
            bokningId,
            bokningsradId);

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravSkidskolebehorighetAsync(context);

        DateTime nu = DateTime.Now;

        return await context.Skidskoletillfalles
            .AsNoTracking()
            .Where(t =>
                t.Typ == "GRUPP" &&
                t.Niva == underlag.Niva &&
                t.SkidskoletillfalleID != underlag.NuvarandeTillfalleID &&
                t.StartDatumTid > nu &&
                (t.Status == "PLANERAD" || t.Status == "FULLBOKAD") &&
                t.MaxDeltagare > 0 &&
                t.Skidlarare.Aktiv &&
                t.Artikel.Aktiv &&
                t.Artikel.Kategori == "SKIDSKOLA" &&
                !t.Skidskoledeltagandes.Any(d =>
                    d.DeltagareID == underlag.DeltagareID))
            .Select(t => new SkidskoletillfalleDTO
            {
                SkidskoletillfalleID = t.SkidskoletillfalleID,
                StartDatumTid = t.StartDatumTid,
                SlutDatumTid = t.SlutDatumTid,
                Niva = t.Niva,
                MaxDeltagare = t.MaxDeltagare,
                Status = t.Status,
                SkidlarareID = t.SkidlarareID,
                Lararnamn = t.Skidlarare.Namn,
                ArtikelID = t.ArtikelID,
                Artikelnamn = t.Artikel.Benamning,
                RowVersion = t.RowVersion,

                AntalDeltagare = t.Skidskoledeltagandes.Count(d =>
                    d.Status != "AVBOKAD" &&
                    d.Bokningsrad.Status != "AVBOKAD" &&
                    d.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD")
            })
            .Where(t =>
                t.AntalDeltagare < t.MaxDeltagare &&
                t.AntalDeltagare < 10)
            .OrderBy(t => t.StartDatumTid)
            .ThenBy(t => t.SkidskoletillfalleID)
            .ToListAsync();
    }

    // Flyttar en framtida gruppskidskoledeltagare till ett annat tillfälle.
    public async Task<(bool Lyckades, string Meddelande)>
        OmbokaDeltagareAsync(
            int bokningId,
            int bokningsradId,
            int nyttTillfalleId,
            byte[] rowVersion)
    {
        if (bokningId <= 0 ||
            bokningsradId <= 0 ||
            nyttTillfalleId <= 0)
        {
            return (false, "Välj en bokning, skidskolepost och ett nytt tillfälle.");
        }

        if (rowVersion == null || rowVersion.Length == 0)
        {
            return (
                false,
                "Postens version saknas. Uppdatera bokningens poster.");
        }

        byte[] forvantadVersion = rowVersion.ToArray();

        await using var strategyContext =
            await _contextFactory.CreateDbContextAsync();

        var strategy = strategyContext.Database.CreateExecutionStrategy();

        try
        {
            return await strategy.ExecuteAsync<
                (bool Lyckades, string Meddelande)>(async () =>
                {
                    await using var context =
                    await _contextFactory.CreateDbContextAsync();

                    await using var transaction =
                    await context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);

                    if (!await HarSkidskolebehorighetAsync(context))
                    {
                        return (false, "Du saknar behörighet att hantera skidskola och privatlektioner.");
                    }

                    var rad = await context.Bokningsrads
                    .Include(r => r.Bokning)
                        .ThenInclude(b => b.Kund)
                    .Include(r => r.Bokning)
                        .ThenInclude(b => b.Betalningsplan)
                            .ThenInclude(p => p!.Betalningsposts)
                    .Include(r => r.Skidskoledeltagandes)
                        .ThenInclude(d => d.Deltagare)
                    .Include(r => r.Skidskoledeltagandes)
                        .ThenInclude(d => d.Skidskoletillfalle)
                    .SingleOrDefaultAsync(r =>
                        r.BokningsradID == bokningsradId &&
                        r.BokningID == bokningId);

                    if (rad == null ||
                    rad.Radtyp != "SKIDSKOLA" ||
                    rad.Status != "AKTIV")
                    {
                        return (
                        false,
                        "En aktiv skidskolepost kunde inte hittas under bokningen.");
                    }

                    if (!rad.RowVersion.SequenceEqual(forvantadVersion))
                    {
                        return (
                        false,
                        "Skidskoleposten har ändrats. Uppdatera och öppna den igen.");
                    }

                    var bokning = rad.Bokning;

                    if (bokning.Bokningsstatus != "UTKAST" &&
                    bokning.Bokningsstatus != "PRELIMINAR" &&
                    bokning.Bokningsstatus != "BEKRAFTAD" &&
                    bokning.Bokningsstatus != "INCHECKAD")
                    {
                        return (
                        false,
                        "Deltagaren kan inte ombokas i bokningens nuvarande status.");
                    }

                    if (!bokning.Kund.Aktiv)
                    {
                        return (false, "Bokningens kund är inaktiv.");
                    }

                    var betalningsplan = bokning.Betalningsplan;

                    if (betalningsplan == null ||
                    betalningsplan.Status != "AKTIV")
                    {
                        return (
                        false,
                        "Bokningen måste ha en aktiv betalningsplan.");
                    }

                    if (betalningsplan.Betalningsposts.Any())
                    {
                        return (
                        false,
                        "Bokningen har betalningsposter. " +
                        "Ombokning med betalningshantering stöds inte här ännu.");
                    }

                    if (rad.Skidskoledeltagandes.Count != 1)
                    {
                        return (
                        false,
                        "Ombokningen kräver exakt ett deltagande på bokningsraden.");
                    }

                    var deltagande = rad.Skidskoledeltagandes.Single();
                    var gammaltTillfalle = deltagande.Skidskoletillfalle;

                    if (deltagande.Status != "BOKAD" ||
                    gammaltTillfalle.Typ != "GRUPP" ||
                    gammaltTillfalle.StartDatumTid <= DateTime.Now ||
                    (gammaltTillfalle.Status != "PLANERAD" &&
                     gammaltTillfalle.Status != "FULLBOKAD"))
                    {
                        return (
                        false,
                        "Endast bokade deltagare på framtida, öppna " +
                        "grupptillfällen kan ombokas här.");
                    }

                    if (deltagande.Deltagare.BokningID != bokningId)
                    {
                        return (
                        false,
                        "Deltagarens kundkoppling stämmer inte med bokningen.");
                    }

                    if (gammaltTillfalle.SkidskoletillfalleID == nyttTillfalleId)
                    {
                        return (false, "Välj ett annat tillfälle än det nuvarande.");
                    }

                    var nyttTillfalle = await context.Skidskoletillfalles
                    .Include(t => t.Artikel)
                    .Include(t => t.Skidlarare)
                    .SingleOrDefaultAsync(t =>
                        t.SkidskoletillfalleID == nyttTillfalleId);

                    if (nyttTillfalle == null ||
                    nyttTillfalle.Typ != "GRUPP")
                    {
                        return (false, "Det nya grupptillfället kunde inte hittas.");
                    }

                    if (nyttTillfalle.StartDatumTid <= DateTime.Now ||
                    (nyttTillfalle.Status != "PLANERAD" &&
                     nyttTillfalle.Status != "FULLBOKAD"))
                    {
                        return (
                        false,
                        "Det nya tillfället måste ligga i framtiden och vara öppet.");
                    }

                    if (nyttTillfalle.Niva != gammaltTillfalle.Niva)
                    {
                        return (
                        false,
                        "Det nya tillfället måste ha samma nivå som det nuvarande.");
                    }

                    if (!nyttTillfalle.Artikel.Aktiv ||
                    nyttTillfalle.Artikel.Kategori != "SKIDSKOLA" ||
                    !nyttTillfalle.Skidlarare.Aktiv)
                    {
                        return (
                        false,
                        "Det nya tillfället saknar aktiv artikel eller aktiv lärare.");
                    }

                    bool annanRegistrering =
                    await context.Skidskoledeltagandes.AnyAsync(d =>
                        d.SkidskoletillfalleID == nyttTillfalleId &&
                        d.DeltagareID == deltagande.DeltagareID &&
                        d.SkidskoledeltagandeID !=
                            deltagande.SkidskoledeltagandeID);

                    if (annanRegistrering)
                    {
                        return (
                        false,
                        "Deltagaren har redan en registrering på det nya tillfället.");
                    }

                    int antalPaNyttTillfalle =
                    await context.Skidskoledeltagandes.CountAsync(d =>
                        d.SkidskoletillfalleID == nyttTillfalleId &&
                        d.Status != "AVBOKAD" &&
                        d.Bokningsrad.Status != "AVBOKAD" &&
                        d.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD");

                    int nyKapacitet = Math.Min(
                    10,
                    (int)nyttTillfalle.MaxDeltagare);

                    if (antalPaNyttTillfalle >= nyKapacitet)
                    {
                        return (false, "Det nya tillfället är fullbokat.");
                    }

                    DateOnly lektionsdatum =
                    DateOnly.FromDateTime(nyttTillfalle.StartDatumTid);

                    // Databasens veckodagar: måndag = 1 och söndag = 7.
                    int veckodag =
                    ((int)nyttTillfalle.StartDatumTid.DayOfWeek + 6) % 7 + 1;

                    int vecka = System.Globalization.ISOWeek.GetWeekOfYear(
                    nyttTillfalle.StartDatumTid);

                    var prisregler = await context.Prisregels
                    .Where(p =>
                        p.ArtikelID == nyttTillfalle.ArtikelID &&
                        p.Aktiv &&
                        p.Prisenhet == "PERSON" &&
                        p.GiltigFran <= lektionsdatum &&
                        (!p.GiltigTill.HasValue ||
                            p.GiltigTill.Value >= lektionsdatum) &&
                        (!p.VeckodagFran.HasValue ||
                            p.VeckodagFran.Value <= veckodag) &&
                        (!p.VeckodagTill.HasValue ||
                            p.VeckodagTill.Value >= veckodag) &&
                        (!p.VeckaFran.HasValue ||
                            p.VeckaFran.Value <= vecka) &&
                        (!p.VeckaTill.HasValue ||
                            p.VeckaTill.Value >= vecka) &&
                        (!p.MinAntal.HasValue || p.MinAntal.Value <= 1) &&
                        (!p.MaxAntal.HasValue || p.MaxAntal.Value >= 1))
                    .ToListAsync();

                    if (prisregler.Count != 1)
                    {
                        return (
                        false,
                        "Exakt en giltig prisregel måste finnas för det nya datumet.");
                    }

                    var prisregel = prisregler.Single();

                    var rabatter = await context.Kundrabatts
                    .Where(r =>
                        r.KundID == bokning.KundID &&
                        r.Aktiv &&
                        r.GiltigFran <= lektionsdatum &&
                        (!r.GiltigTill.HasValue ||
                            r.GiltigTill.Value >= lektionsdatum))
                    .Select(r => r.RabattProcent)
                    .ToListAsync();

                    if (rabatter.Count > 1)
                    {
                        return (
                        false,
                        "Flera kundrabatter är giltiga för lektionen. " +
                        "Kontrollera kundens rabattavtal.");
                    }

                    decimal rabattProcent =
                    rabatter.Count == 0 ? 0m : rabatter[0];

                    if (rabattProcent < 0m || rabattProcent > 100m)
                    {
                        return (
                        false,
                        "Kundens rabatt måste vara mellan 0 och 100 procent.");
                    }

                    decimal rabattBelopp = decimal.Round(
                    prisregel.Belopp * rabattProcent / 100m,
                    2,
                    MidpointRounding.AwayFromZero);

                    decimal nyttRadbelopp = prisregel.Belopp - rabattBelopp;

                    decimal ovrigaAktivaBelopp =
                    await context.Bokningsrads
                        .Where(r =>
                            r.BokningID == bokningId &&
                            r.BokningsradID != bokningsradId &&
                            r.Status == "AKTIV")
                        .SumAsync(r =>
                            (decimal?)(
                                r.Antal * r.Enhetspris - r.RabattBelopp))
                    ?? 0m;

                    // Uteslut deltagaren som flyttas eftersom databasen
                    // ännu innehåller den gamla kopplingen.
                    int kvarPaGammaltTillfalle =
                    await context.Skidskoledeltagandes.CountAsync(d =>
                        d.SkidskoletillfalleID ==
                            gammaltTillfalle.SkidskoletillfalleID &&
                        d.SkidskoledeltagandeID !=
                            deltagande.SkidskoledeltagandeID &&
                        d.Status != "AVBOKAD" &&
                        d.Bokningsrad.Status != "AVBOKAD" &&
                        d.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD");

                    int gammalKapacitet = Math.Min(
                    10,
                    (int)gammaltTillfalle.MaxDeltagare);

                    // Ändra den befintliga registreringen, inte deltagaren eller bokningen.
                    deltagande.Skidskoletillfalle = nyttTillfalle;
                    deltagande.SkidskoletillfalleID = nyttTillfalleId;

                    gammaltTillfalle.Status =
                    kvarPaGammaltTillfalle >= gammalKapacitet
                        ? "FULLBOKAD"
                        : "PLANERAD";

                    nyttTillfalle.Status =
                    antalPaNyttTillfalle + 1 >= nyKapacitet
                        ? "FULLBOKAD"
                        : "PLANERAD";

                    context.Entry(gammaltTillfalle)
                    .Property(t => t.Status)
                    .IsModified = true;

                    context.Entry(nyttTillfalle)
                    .Property(t => t.Status)
                    .IsModified = true;

                    var person = deltagande.Deltagare;

                    rad.ArtikelID = nyttTillfalle.ArtikelID;
                    rad.PrisregelID = prisregel.PrisregelID;
                    rad.Beskrivning =
                    $"Gruppskidskola {nyttTillfalle.Niva}, " +
                    $"{nyttTillfalle.StartDatumTid:yyyy-MM-dd HH:mm} - " +
                    $"{person.Fornamn} {person.Efternamn}";
                    rad.Antal = 1m;
                    rad.Enhetspris = prisregel.Belopp;
                    rad.MomsProcent = nyttTillfalle.Artikel.MomsProcent;
                    rad.RabattProcent = rabattProcent;
                    rad.RabattBelopp = rabattBelopp;
                    rad.PrisRegistreratDatum = DateTime.UtcNow;

                    context.Entry(rad)
                    .Property(r => r.RowVersion)
                    .OriginalValue = forvantadVersion;

                    // Befintlig struktur lagrar skyddets avgift utanför bokningsraderna.
                    decimal skyddsavgift =
                    bokning.Avbestallningsskydd ? 300m : 0m;

                    betalningsplan.Totalbelopp =
                    ovrigaAktivaBelopp + nyttRadbelopp + skyddsavgift;

                    bokning.SenastAndradDatum = DateTime.UtcNow;

                    context.Entry(bokning)
                    .Property(b => b.SenastAndradDatum)
                    .IsModified = true;

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return (
                    true,
                    $"{person.Fornamn} {person.Efternamn} har ombokats till " +
                    $"{nyttTillfalle.StartDatumTid:yyyy-MM-dd HH:mm}. " +
                    $"Bokning {bokning.Bokningsnummer}, " +
                    $"nytt totalbelopp {betalningsplan.Totalbelopp:N2} kr.");
                });
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Bokningen eller ett tillfälle har ändrats. " +
                "Uppdatera listan och öppna posten igen.");
        }
        catch (SqlException ex)
            when (ex.Number == 1205 || ex.Number == 1222)
        {
            return (
                false,
                "En annan ändring pågår. Uppdatera listan och försök igen.");
        }
        catch (DbUpdateException)
        {
            return (
                false,
                "Deltagaren kunde inte ombokas. " +
                "Uppdatera listan och kontrollera uppgifterna.");
        }
    }

    // PB-032: Hämtar registrerade deltagare utan att ändra bokningsposterna.
    public async Task<List<SkidskoleDeltagareDTO>> HamtaDeltagarlistaAsync(
        int tillfalleId)
    {
        if (tillfalleId <= 0)
        {
            return new List<SkidskoleDeltagareDTO>();
        }

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravSkidskolebehorighetAsync(context);

        return await context.Skidskoledeltagandes
            .AsNoTracking()
            .Where(d =>
                d.SkidskoletillfalleID == tillfalleId &&
                d.Status != "AVBOKAD" &&
                d.Bokningsrad.Status != "AVBOKAD" &&
                d.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD")
            .OrderBy(d => d.Deltagare.Efternamn)
            .ThenBy(d => d.Deltagare.Fornamn)
            .ThenBy(d => d.SkidskoledeltagandeID)
            .Select(d => new SkidskoleDeltagareDTO
            {
                SkidskoledeltagandeID = d.SkidskoledeltagandeID,
                DeltagareID = d.DeltagareID,

                Namn = (
                    d.Deltagare.Fornamn + " " +
                    d.Deltagare.Efternamn).Trim(),

                Fodelsedatum = d.Deltagare.Fodelsedatum,
                Niva = d.Skidskoletillfalle.Niva,

                Kundnummer =
                    d.Bokningsrad.Bokning.Kund.Kundnummer,

                KundNamn = d.Bokningsrad.Bokning.Kund.Privatkund != null
                    ? (
                        d.Bokningsrad.Bokning.Kund.Privatkund.Fornamn +
                        " " +
                        d.Bokningsrad.Bokning.Kund.Privatkund.Efternamn
                      ).Trim()
                    : d.Bokningsrad.Bokning.Kund.Foretagskund != null
                        ? d.Bokningsrad.Bokning.Kund.Foretagskund.Foretagsnamn
                        : string.Empty,

                Bokningsnummer =
                    d.Bokningsrad.Bokning.Bokningsnummer,

                Status = d.Status
            })
            .ToListAsync();
    }
}