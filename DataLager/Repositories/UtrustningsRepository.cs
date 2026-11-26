using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EntitetsLager.Database;
using Microsoft.EntityFrameworkCore;

namespace DataLager;

public sealed partial class UtrustningsRepository
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;

    public UtrustningsRepository(
        IDbContextFactory<SkiCenterDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    #region Hämta typer och kunder

    public async Task<List<Utrustningstyp>> HamtaTyperAsync()
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        return await context.Set<Utrustningstyp>()
            .AsNoTracking()
            .Where(typ => typ.Aktiv)
            .OrderBy(typ => typ.Namn)
            .ToListAsync();
    }

    public async Task<List<Kund>> HamtaKunderAsync()
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        return await context.Set<Kund>()
            .AsNoTracking()
            .Include(kund => kund.Privatkund)
            .Include(kund => kund.Foretagskund)
            .Where(kund => kund.Aktiv)
            .OrderBy(kund => kund.Kundnummer)
            .ToListAsync();
    }

    #endregion

    #region Sök utrustning

    // Exakt matchning. S1 ger därför inte träff på S10.
    // Tom söktext visar alla exemplar.
    public async Task<List<Utrustningsenhet>> SokAsync(string soktext)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        var query = context.Set<Utrustningsenhet>()
            .AsNoTracking()
            .Include(enhet => enhet.Utrustningstyp)
            .Include(enhet => enhet.UthyrdUtrustningsenhets)
                .ThenInclude(u => u.Uthyrning)
                    .ThenInclude(u => u.Bokningsrad)
                        .ThenInclude(r => r.Bokning)
                            .ThenInclude(b => b.Kund)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(soktext))
        {
            string text = soktext.Trim();

            query = query.Where(enhet =>
                enhet.Inventarienummer == text ||
                enhet.Utrustningstyp.Namn == text ||
                enhet.Utrustningstyp.Kategori == text ||
                enhet.UthyrdUtrustningsenhets.Any(u =>
                    u.Uthyrning.Bokningsrad.Bokning.Bokningsnummer == text ||
                    u.Uthyrning.Bokningsrad.Bokning.Kund.Kundnummer == text));
        }

        return await query
            .OrderBy(enhet => enhet.Inventarienummer)
            .ToListAsync();
    }

    public async Task<List<Utrustningsenhet>> HamtaLedigaEnheterAsync(
    DateTime franDatum,
    DateTime tillDatum,
    int? exkluderaUthyrningId = null)
    {
        if (franDatum >= tillDatum)
        {
            return new List<Utrustningsenhet>();
        }

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        var upptagnaEnhetsID = AktivaReservationer(context)
            .Where(uthyrd =>
                (!exkluderaUthyrningId.HasValue ||
                    uthyrd.UthyrningID != exkluderaUthyrningId.Value) &&
                uthyrd.Uthyrning.FranDatumTid < tillDatum &&
                uthyrd.Uthyrning.TillDatumTid > franDatum)
            .Select(uthyrd => uthyrd.UtrustningsenhetID);

        return await context.Set<Utrustningsenhet>()
            .AsNoTracking()
            .Include(enhet => enhet.Utrustningstyp)
            .Where(enhet =>
                enhet.Aktiv &&
                enhet.Status == "TILLGANGLIG" &&
                enhet.Utrustningstyp.Aktiv &&
                enhet.Utrustningstyp.Artikel.Aktiv &&
                !upptagnaEnhetsID.Contains(enhet.UtrustningsenhetID))
            .OrderBy(enhet => enhet.Inventarienummer)
            .ToListAsync();
    }

    // Hämtar underlaget för ändring av en befintlig utrustningspost.
    public async Task<Bokningsrad?> HamtaUthyrningspostAsync(
        int bokningId,
        int bokningsradId)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        return await context.Set<Bokningsrad>()
            .AsNoTracking()
            .Include(r => r.Bokning)
            .Include(r => r.Uthyrning)
                .ThenInclude(u => u!.UthyrdUtrustningsenhets)
                    .ThenInclude(u => u.Utrustningsenhet)
                        .ThenInclude(e => e.Utrustningstyp)
            .SingleOrDefaultAsync(r =>
                r.BokningID == bokningId &&
                r.BokningsradID == bokningsradId &&
                r.Radtyp == "UTRUSTNING");
    }

    #endregion

    #region Registrera utrustning

    public async Task RegistreraAsync(Utrustningsenhet enhet)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        bool typFinns = await context.Set<Utrustningstyp>()
            .AnyAsync(typ =>
                typ.UtrustningstypID == enhet.UtrustningstypID &&
                typ.Aktiv);

        if (!typFinns)
        {
            throw new InvalidOperationException(
                "Utrustningstypen finns inte eller är inaktiv.");
        }

        bool nummerFinns = await context.Set<Utrustningsenhet>()
            .AnyAsync(befintlig =>
                befintlig.Inventarienummer == enhet.Inventarienummer);

        if (nummerFinns)
        {
            throw new InvalidOperationException(
                "Inventarienumret används redan.");
        }

        context.Set<Utrustningsenhet>().Add(enhet);

        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            await using var kontrollContext =
                await _contextFactory.CreateDbContextAsync();

            bool dubblett = await kontrollContext
                .Set<Utrustningsenhet>()
                .AnyAsync(befintlig =>
                    befintlig.Inventarienummer == enhet.Inventarienummer);

            if (dubblett)
            {
                throw new InvalidOperationException(
                    "Inventarienumret används redan.");
            }

            throw;
        }
    }

    #endregion


    #region Skapa uthyrningsbokning

    public async Task<(string Bokningsnummer, decimal Totalbelopp)>
    SkapaUthyrningsbokningAsync(
        int kundId,
        int utrustningsenhetId,
        DateTime franDatum,
        DateTime tillDatum,
        int anvandareId,
        int? befintligBokningId = null)
    {
        if (kundId <= 0 || utrustningsenhetId <= 0)
        {
            throw new ArgumentException(
                "Välj en kund och en utrustningsenhet.");
        }

        if (anvandareId <= 0)
        {
            throw new ArgumentException(
                "En giltig inloggad användare krävs.");
        }

        // Utrustning får bokas från i dag, men inte bakåt i tiden.
        if (franDatum.Date < DateTime.Today)
        {
            throw new ArgumentException(
                "Hyresperiodens startdatum får inte ligga före dagens datum.");
        }

        TimeSpan period = tillDatum - franDatum;
        int antalDagar = period.Days;

        if (antalDagar < 1 ||
            period != TimeSpan.FromDays(antalDagar))
        {
            throw new ArgumentException(
                "Hyresperioden måste vara minst ett dygn och anges i hela dygn.");
        }

        if (befintligBokningId.HasValue &&
            befintligBokningId.Value <= 0)
        {
            throw new ArgumentException(
                "Välj en giltig bokning.");
        }

        await using var strategyContext =
            await _contextFactory.CreateDbContextAsync();

        var strategy =
            strategyContext.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var context =
                await _contextFactory.CreateDbContextAsync();

            // Tillgänglighet, bokningsrad och total sparas tillsammans.
            await using var transaction =
                await context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            var kund = await context.Set<Kund>()
                .Include(k => k.Kundrabatts)
                .FirstOrDefaultAsync(k =>
                    k.KundID == kundId && k.Aktiv);

            if (kund is null)
            {
                throw new InvalidOperationException(
                    "Kunden hittades inte eller är inaktiv.");
            }

            // Använd ID:t från den inloggade sessionen.
            var anstalld = await context.Set<Anvandare>()
                .SingleOrDefaultAsync(a =>
                    a.AnvandareID == anvandareId &&
                    a.Aktiv);

            if (anstalld is null)
            {
                throw new InvalidOperationException(
                    "Den inloggade användaren finns inte eller är inaktiv.");
            }

            Bokning? befintligBokning = null;

            // Kontrollera kund och status igen inne i transaktionen.
            if (befintligBokningId.HasValue)
            {
                befintligBokning = await context.Set<Bokning>()
                    .Include(b => b.Betalningsplan)
                    .SingleOrDefaultAsync(b =>
                        b.BokningID == befintligBokningId.Value);

                if (befintligBokning is null ||
                    befintligBokning.KundID != kundId)
                {
                    throw new InvalidOperationException(
                        "Bokningen hittades inte eller tillhör en annan kund.");
                }

                if (befintligBokning.Bokningsstatus != "UTKAST" &&
                    befintligBokning.Bokningsstatus != "PRELIMINAR" &&
                    befintligBokning.Bokningsstatus != "BEKRAFTAD" &&
                    befintligBokning.Bokningsstatus != "INCHECKAD")
                {
                    throw new InvalidOperationException(
                        "Bokningen kan inte kompletteras i sin nuvarande status.");
                }

                if (befintligBokning.Betalningsplan is null ||
                    befintligBokning.Betalningsplan.Status != "AKTIV")
                {
                    throw new InvalidOperationException(
                        "Bokningen måste ha en aktiv betalningsplan för att kompletteras.");
                }
            }

            // Utrustning och prisregler.
            var enhet = await context.Set<Utrustningsenhet>()
                .Include(e => e.Utrustningstyp)
                    .ThenInclude(t => t.Artikel)
                        .ThenInclude(a => a.Prisregels)
                .FirstOrDefaultAsync(e =>
                    e.UtrustningsenhetID == utrustningsenhetId);

            if (enhet is null)
            {
                throw new InvalidOperationException(
                    "Utrustningsenheten finns inte i databasen.");
            }

            if (!enhet.Aktiv)
            {
                throw new InvalidOperationException(
                    "Utrustningsenheten är inaktiv.");
            }

            if (enhet.Status != "TILLGANGLIG")
            {
                throw new InvalidOperationException(
                    $"Utrustningens status är '{enhet.Status}'.");
            }

            if (!enhet.Utrustningstyp.Aktiv)
            {
                throw new InvalidOperationException(
                    "Utrustningstypen är inaktiv.");
            }

            if (!enhet.Utrustningstyp.Artikel.Aktiv)
            {
                throw new InvalidOperationException(
                    "Artikeln som utrustningstypen är kopplad till är inaktiv.");
            }

            // Kontrollera överlappande reservationer oavsett kund.
            bool redanBokad = await AktivaReservationer(context)
                .AnyAsync(u =>
                    u.UtrustningsenhetID == utrustningsenhetId &&
                    u.Uthyrning.FranDatumTid < tillDatum &&
                    u.Uthyrning.TillDatumTid > franDatum);

            if (redanBokad)
            {
                throw new InvalidOperationException(
                    "Utrustningen är redan bokad under den valda perioden. " +
                    "Sök efter ledig utrustning igen.");
            }

            // Paketpris för exakt antal dagar, giltigt vid hyresstart.
            DateOnly hyresstart = DateOnly.FromDateTime(franDatum);

            var prisregel = enhet.Utrustningstyp.Artikel.Prisregels
                .Where(p =>
                    p.Aktiv &&
                    p.Prisenhet == "PAKET" &&
                    p.Periodkod == "ANTAL_DAGAR" &&
                    p.MinAntal == antalDagar &&
                    p.MaxAntal == antalDagar &&
                    p.GiltigFran <= hyresstart &&
                    (!p.GiltigTill.HasValue ||
                     p.GiltigTill.Value >= hyresstart))
                .OrderByDescending(p => p.GiltigFran)
                .ThenByDescending(p => p.PrisregelID)
                .FirstOrDefault();

            if (prisregel is null)
            {
                throw new InvalidOperationException(
                    $"Det saknas ett giltigt paketpris för " +
                    $"{enhet.Utrustningstyp.Namn} i {antalDagar} dagar. " +
                    "Ingen bokningspost har sparats.");
            }

            // Beräkna pris och rabatt.
            var rabatter = kund.Kundrabatts
                .Where(r =>
                    r.Aktiv &&
                    r.GiltigFran <= hyresstart &&
                    (!r.GiltigTill.HasValue ||
                     r.GiltigTill.Value >= hyresstart))
                .ToList();

            if (rabatter.Count > 1)
            {
                throw new InvalidOperationException(
                    "Flera kundrabatter är giltiga vid hyresstart. " +
                    "Kontrollera kundens rabattavtal.");
            }

            decimal rabattProcent =
                rabatter.Count == 0
                    ? 0m
                    : rabatter[0].RabattProcent;

            if (rabattProcent < 0m || rabattProcent > 100m)
            {
                throw new InvalidOperationException(
                    "Kundens rabatt måste vara mellan 0 och 100 procent.");
            }

            decimal bruttoBelopp = prisregel.Belopp;

            decimal rabattBelopp = decimal.Round(
                bruttoBelopp * rabattProcent / 100m,
                2,
                MidpointRounding.AwayFromZero);

            decimal totalbelopp = bruttoBelopp - rabattBelopp;
            DateTime nu = DateTime.UtcNow;

            Bokning bokning;

            if (befintligBokning != null)
            {
                bokning = befintligBokning;

                // Behåll tidigare tjänster och tillval i totalbeloppet.
                bokning.Betalningsplan!.Totalbelopp += totalbelopp;
                bokning.SenastAndradDatum = nu;

                context.Entry(bokning)
                    .Property(b => b.SenastAndradDatum)
                    .IsModified = true;
            }
            else
            {
                // Utgå från högsta bokningsnummer, inte antal poster.
                var bokningsnummerLista = await context.Set<Bokning>()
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
                    throw new InvalidOperationException(
                        "Bokningsnummerserien är slut.");
                }

                string bokningsnummer =
                    $"B{senasteNummer + 1:D4}";

                bokning = new Bokning
                {
                    Bokningsnummer = bokningsnummer,
                    KundID = kundId,
                    SkapadAvAnvandareID = anstalld.AnvandareID,
                    SkapadDatum = nu,
                    SenastAndradDatum = nu,
                    Bokningsstatus = "BEKRAFTAD",
                    Avbestallningsskydd = false,

                    Betalningsplan = new Betalningsplan
                    {
                        Totalbelopp = totalbelopp,
                        SkapadDatum = nu,
                        Status = "AKTIV"
                    }
                };

                context.Set<Bokning>().Add(bokning);
            }

            // Ett paket för ett utrustningsexemplar.
            // Enhetspriset sparas för att bevara bokningens pris.
            bokning.Bokningsrads.Add(new Bokningsrad
            {
                ArtikelID = enhet.Utrustningstyp.ArtikelID,
                PrisregelID = prisregel.PrisregelID,
                Radtyp = "UTRUSTNING",

                Beskrivning =
                    $"{enhet.Utrustningstyp.Namn} " +
                    $"({enhet.Inventarienummer}), {antalDagar} dagar",

                Antal = 1m,
                Enhetspris = prisregel.Belopp,
                MomsProcent = enhet.Utrustningstyp.Artikel.MomsProcent,
                RabattProcent = rabattProcent,
                RabattBelopp = rabattBelopp,
                PrisRegistreratDatum = nu,
                Status = "AKTIV",

                Uthyrning = new Uthyrning
                {
                    FranDatumTid = franDatum,
                    TillDatumTid = tillDatum,
                    Status = "RESERVERAD",

                    UthyrdUtrustningsenhets =
                {
                    new UthyrdUtrustningsenhet
                    {
                        UtrustningsenhetID = utrustningsenhetId,
                        Status = "RESERVERAD"
                    }
                }
                }
            });

            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            return (
                Bokningsnummer: bokning.Bokningsnummer,
                Totalbelopp: bokning.Betalningsplan!.Totalbelopp);
        });
    }

    // PB-013: Ändrar en befintlig utrustningspost utan att skapa en ny bokning.
    public async Task<(string Bokningsnummer, decimal Totalbelopp)>
        UppdateraUthyrningsbokningAsync(
            int bokningId,
            int bokningsradId,
            int utrustningsenhetId,
            DateTime franDatum,
            DateTime tillDatum,
            byte[] rowVersion)
    {
        if (bokningId <= 0 ||
            bokningsradId <= 0 ||
            utrustningsenhetId <= 0)
        {
            throw new ArgumentException(
                "Välj en bokning, utrustningspost och utrustningsenhet.");
        }

        if (franDatum.Date < DateTime.Today)
        {
            throw new ArgumentException(
                "Hyresperiodens startdatum får inte ligga före dagens datum.");
        }

        TimeSpan period = tillDatum - franDatum;
        int antalDagar = period.Days;

        if (antalDagar < 1 ||
            period != TimeSpan.FromDays(antalDagar))
        {
            throw new ArgumentException(
                "Hyresperioden måste vara minst ett dygn och anges i hela dygn.");
        }

        if (rowVersion == null || rowVersion.Length == 0)
        {
            throw new ArgumentException(
                "Postens version saknas. Uppdatera bokningens poster.");
        }

        byte[] forvantadVersion = rowVersion.ToArray();

        await using var strategyContext =
            await _contextFactory.CreateDbContextAsync();

        var strategy = strategyContext.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var context =
                await _contextFactory.CreateDbContextAsync();

            await using var transaction =
                await context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            var rad = await context.Set<Bokningsrad>()
                .Include(r => r.Bokning)
                    .ThenInclude(b => b.Betalningsplan)
                        .ThenInclude(p => p!.Betalningsposts)
                .Include(r => r.Bokning)
                    .ThenInclude(b => b.Kund)
                        .ThenInclude(k => k.Kundrabatts)
                .Include(r => r.Uthyrning)
                    .ThenInclude(u => u!.UthyrdUtrustningsenhets)
                .SingleOrDefaultAsync(r =>
                    r.BokningsradID == bokningsradId &&
                    r.BokningID == bokningId);

            if (rad == null ||
                rad.Radtyp != "UTRUSTNING" ||
                rad.Status != "AKTIV")
            {
                throw new InvalidOperationException(
                    "En aktiv utrustningspost kunde inte hittas under bokningen.");
            }

            if (!rad.RowVersion.SequenceEqual(forvantadVersion))
            {
                throw new InvalidOperationException(
                    "Utrustningsposten har ändrats. " +
                    "Uppdatera listan och öppna posten igen.");
            }

            var bokning = rad.Bokning;

            if (bokning.Bokningsstatus != "UTKAST" &&
                bokning.Bokningsstatus != "PRELIMINAR" &&
                bokning.Bokningsstatus != "BEKRAFTAD" &&
                bokning.Bokningsstatus != "INCHECKAD")
            {
                throw new InvalidOperationException(
                    "Utrustningen kan inte ändras i bokningens nuvarande status.");
            }

            var kund = bokning.Kund;

            if (!kund.Aktiv)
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
                    "Ändring med betalningshantering stöds inte här ännu.");
            }

            var uthyrning = rad.Uthyrning;

            if (uthyrning == null ||
                uthyrning.Status != "RESERVERAD" ||
                uthyrning.UthyrdUtrustningsenhets.Count != 1)
            {
                throw new InvalidOperationException(
                    "Ändringen kräver en reserverad uthyrning med exakt ett exemplar.");
            }

            var gammalKoppling =
                uthyrning.UthyrdUtrustningsenhets.Single();

            if (uthyrning.FranDatumTid <= DateTime.Now ||
                gammalKoppling.Status != "RESERVERAD" ||
                gammalKoppling.UtlamnadDatumTid.HasValue ||
                gammalKoppling.AterlamnadDatumTid.HasValue)
            {
                throw new InvalidOperationException(
                    "Påbörjad uthyrning eller utlämnad utrustning " +
                    "kan inte ändras med denna funktion.");
            }

            // Kontrollera datum även inne i transaktionen.
            if (franDatum.Date < DateTime.Today)
            {
                throw new ArgumentException(
                    "Hyresperiodens startdatum får inte ligga före dagens datum.");
            }

            var enhet = await context.Set<Utrustningsenhet>()
                .Include(e => e.Utrustningstyp)
                    .ThenInclude(t => t.Artikel)
                        .ThenInclude(a => a.Prisregels)
                .SingleOrDefaultAsync(e =>
                    e.UtrustningsenhetID == utrustningsenhetId);

            if (enhet == null ||
                !enhet.Aktiv ||
                enhet.Status != "TILLGANGLIG" ||
                !enhet.Utrustningstyp.Aktiv ||
                !enhet.Utrustningstyp.Artikel.Aktiv)
            {
                throw new InvalidOperationException(
                    "Den valda utrustningsenheten är inte tillgänglig eller aktiv.");
            }

            // Den egna reservationen får inte räknas som en konflikt.
            bool redanBokad = await AktivaReservationer(context)
                .AnyAsync(u =>
                    u.UtrustningsenhetID == utrustningsenhetId &&
                    u.UthyrningID != uthyrning.UthyrningID &&
                    u.Uthyrning.FranDatumTid < tillDatum &&
                    u.Uthyrning.TillDatumTid > franDatum);

            if (redanBokad)
            {
                throw new InvalidOperationException(
                    "Utrustningen är redan bokad under den nya perioden. " +
                    "Välj ett annat exemplar eller andra datum.");
            }

            DateOnly hyresstart = DateOnly.FromDateTime(franDatum);

            // Samma paketprisurval som vid skapande av utrustningsbokning.
            var prisregel = enhet.Utrustningstyp.Artikel.Prisregels
                .Where(p =>
                    p.Aktiv &&
                    p.Prisenhet == "PAKET" &&
                    p.Periodkod == "ANTAL_DAGAR" &&
                    p.MinAntal == antalDagar &&
                    p.MaxAntal == antalDagar &&
                    p.GiltigFran <= hyresstart &&
                    (!p.GiltigTill.HasValue ||
                        p.GiltigTill.Value >= hyresstart))
                .OrderByDescending(p => p.GiltigFran)
                .ThenByDescending(p => p.PrisregelID)
                .FirstOrDefault();

            if (prisregel == null)
            {
                throw new InvalidOperationException(
                    $"Det saknas ett giltigt paketpris för " +
                    $"{enhet.Utrustningstyp.Namn} i {antalDagar} dagar.");
            }

            var rabatter = kund.Kundrabatts
                .Where(r =>
                    r.Aktiv &&
                    r.GiltigFran <= hyresstart &&
                    (!r.GiltigTill.HasValue ||
                        r.GiltigTill.Value >= hyresstart))
                .ToList();

            if (rabatter.Count > 1)
            {
                throw new InvalidOperationException(
                    "Flera kundrabatter är giltiga vid hyresstart. " +
                    "Kontrollera kundens rabattavtal.");
            }

            decimal rabattProcent =
                rabatter.Count == 0 ? 0m : rabatter[0].RabattProcent;

            if (rabattProcent < 0m || rabattProcent > 100m)
            {
                throw new InvalidOperationException(
                    "Kundens rabatt måste vara mellan 0 och 100 procent.");
            }

            decimal rabattBelopp = decimal.Round(
                prisregel.Belopp * rabattProcent / 100m,
                2,
                MidpointRounding.AwayFromZero);

            decimal nyttRadbelopp = prisregel.Belopp - rabattBelopp;

            decimal ovrigaAktivaBelopp =
                await context.Set<Bokningsrad>()
                    .Where(r =>
                        r.BokningID == bokningId &&
                        r.BokningsradID != bokningsradId &&
                        r.Status == "AKTIV")
                    .SumAsync(r =>
                        (decimal?)(
                            r.Antal * r.Enhetspris - r.RabattBelopp))
                ?? 0m;

            // Kopplingens nyckel innehåller utrustningsenhetens ID.
            // Vid exemplarbyte ersätts därför den ej påbörjade kopplingen.
            if (gammalKoppling.UtrustningsenhetID != utrustningsenhetId)
            {
                context.Set<UthyrdUtrustningsenhet>()
                    .Remove(gammalKoppling);

                uthyrning.UthyrdUtrustningsenhets.Add(
                    new UthyrdUtrustningsenhet
                    {
                        Uthyrning = uthyrning,
                        UtrustningsenhetID = utrustningsenhetId,
                        Status = "RESERVERAD"
                    });
            }

            uthyrning.FranDatumTid = franDatum;
            uthyrning.TillDatumTid = tillDatum;

            rad.ArtikelID = enhet.Utrustningstyp.ArtikelID;
            rad.PrisregelID = prisregel.PrisregelID;
            rad.Beskrivning =
                $"{enhet.Utrustningstyp.Namn} " +
                $"({enhet.Inventarienummer}), {antalDagar} dagar";
            rad.Antal = 1m;
            rad.Enhetspris = prisregel.Belopp;
            rad.MomsProcent = enhet.Utrustningstyp.Artikel.MomsProcent;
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
                Bokningsnummer: bokning.Bokningsnummer,
                Totalbelopp: betalningsplan.Totalbelopp);
        });
    }
    #region Ändra utrustningsstatus - PB-026



    public async Task AndraUtrustningsstatusAsync(
        int utrustningsenhetId,
        string nyStatus)
    {
        if (utrustningsenhetId <= 0)
        {
            throw new ArgumentException(
                "Välj en giltig utrustningsenhet.");
        }

        if (nyStatus != "TRASIG" &&
            nyStatus != "SERVICE" &&
            nyStatus != "TILLGANGLIG")
        {
            throw new ArgumentException(
                "Status måste vara TRASIG, SERVICE eller TILLGANGLIG.");
        }

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        var utrustning = await context.Set<Utrustningsenhet>()
            .FirstOrDefaultAsync(u =>
                u.UtrustningsenhetID == utrustningsenhetId);

        if (utrustning == null)
        {
            throw new InvalidOperationException(
                "Utrustningen kunde inte hittas.");
        }

        if (!utrustning.Aktiv)
        {
            throw new InvalidOperationException(
                "Inaktiv utrustning kan inte ändras.");
        }

        if (utrustning.Status == "UTHYRD" ||
            utrustning.Status == "RESERVERAD")
        {
            throw new InvalidOperationException(
                "Uthyrd eller reserverad utrustning kan inte ändras här.");
        }

        if (utrustning.Status == nyStatus)
        {
            throw new InvalidOperationException(
                "Utrustningen har redan den valda statusen.");
        }

        if (nyStatus == "TILLGANGLIG" &&
            utrustning.Status != "TRASIG" &&
            utrustning.Status != "SERVICE")
        {
            throw new InvalidOperationException(
                "Endast trasig utrustning eller utrustning på service kan återställas.");
        }

        // Kontrollera om utrustningen är kopplad till en
        // pågående uthyrning innan status ändras.
        bool harPagaendeUthyrning =
            await context.Set<UthyrdUtrustningsenhet>()
                .AnyAsync(uthyrd =>
                    uthyrd.UtrustningsenhetID == utrustningsenhetId &&
                    uthyrd.Uthyrning.Status != "AVBOKAD" &&
                    uthyrd.Uthyrning.FranDatumTid <= DateTime.Now &&
                    uthyrd.Uthyrning.TillDatumTid > DateTime.Now);

        if (harPagaendeUthyrning)
        {
            throw new InvalidOperationException(
                "Utrustningen har en pågående uthyrning och kan inte ändra status.");
        }

        string tidigareStatus = utrustning.Status;

        utrustning.Status = nyStatus;

        // Spara historik över statusändringen.
        context.Set<Utrustningsstatushistorik>().Add(
            new Utrustningsstatushistorik
            {
                UtrustningsenhetID = utrustningsenhetId,
                TidigareStatus = tidigareStatus,
                NyStatus = nyStatus,
                AndradDatum = DateTime.UtcNow
            });

        await context.SaveChangesAsync();
    }


    #endregion
    // PB-051: samma reservationsurval används vid sökning, nybokning och ombokning.
    // Grundstatus på Utrustningsenhet beskriver exemplaret. Reservationens period
    // lagras på Uthyrning och kopplas till exemplaret via UthyrdUtrustningsenhet.
    private static IQueryable<UthyrdUtrustningsenhet> AktivaReservationer(
        SkiCenterDbContext context)
    {
        return context.Set<UthyrdUtrustningsenhet>()
            .Where(u =>
                u.Status != "AVBOKAD" &&
                u.Uthyrning.Status != "AVBOKAD" &&
                u.Uthyrning.Bokningsrad.Status == "AKTIV" &&
                u.Uthyrning.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD");
    }
    #endregion


    #region Utlämning och Återlämning PB-024 och PB-025

    // Hämtar en uthyrningskoppling för utlämning eller återlämning
    public async Task<UthyrdUtrustningsenhet?> HamtaUthyrdUtrustningAsync(
        int uthyrningId,
        int utrustningsenhetId)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        return await context.Set<UthyrdUtrustningsenhet>()
            .Include(u => u.Utrustningsenhet)
            .Include(u => u.Uthyrning)
                .ThenInclude(u => u.Bokningsrad)
            .FirstOrDefaultAsync(u =>
                (uthyrningId <= 0 || u.UthyrningID == uthyrningId) &&
                u.UtrustningsenhetID == utrustningsenhetId);
    }

    // PB-024 Registrerar utlämning
    // PB-028: Gamla anrop får inte lämna ut utrustning utan ekonomival.
    public Task RegistreraUtlamningAsync(int uthyrningId, int utrustningsenhetId)
    {
        throw new InvalidOperationException(
            "Utlämning kräver ett ekonomival. Använd PB-028-flödet i utrustningsvyn.");
    }

    // PB-025 Registrerar återlämning
    public async Task RegistreraAterlamningAsync(int uthyrningId, int utrustningsenhetId)
    {
        if (uthyrningId <= 0 || utrustningsenhetId <= 0)
            throw new ArgumentException("Välj en specifik uthyrning och ett exemplar.");

        await using var strategyDb = await _contextFactory.CreateDbContextAsync();
        var strategy = strategyDb.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var context = await _contextFactory.CreateDbContextAsync();
            await using var transaction = await context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

            var koppling = await context.Set<UthyrdUtrustningsenhet>()
                .Include(k => k.Utrustningsenhet)
                .Include(k => k.Uthyrning).ThenInclude(u => u.Bokningsrad).ThenInclude(r => r.Bokning)
                .SingleOrDefaultAsync(k => k.UthyrningID == uthyrningId &&
                    k.UtrustningsenhetID == utrustningsenhetId);

            if (koppling == null)
                throw new InvalidOperationException("Exemplaret hittades inte på vald uthyrning.");
            if (koppling.AterlamnadDatumTid.HasValue || koppling.Status == "ATERLAMNAD")
                throw new InvalidOperationException("Exemplaret är redan återlämnat.");
            if (koppling.Status != "UTLAMNAD" && koppling.Status != "UTHYRD")
                throw new InvalidOperationException("Endast utlämnad utrustning kan återlämnas.");

            // Datum och bokningsstatus får inte dölja fysisk utrustning som är kvar ute.
            koppling.Status = "ATERLAMNAD";
            koppling.AterlamnadDatumTid = DateTime.Now;

            bool annanUtelamning = await context.Set<UthyrdUtrustningsenhet>().AnyAsync(k =>
                k.UtrustningsenhetID == utrustningsenhetId && k.UthyrningID != uthyrningId &&
                (k.Status == "UTLAMNAD" || k.Status == "UTHYRD") && !k.AterlamnadDatumTid.HasValue);
            var enhet = koppling.Utrustningsenhet;
            if (enhet.Status == "UTHYRD" && !annanUtelamning)
                enhet.Status = "TILLGANGLIG";
            // TRASIG, SERVICE och andra verkstadsstatusar får inte skrivas över.
            // Framtida reservationer hanteras fortfarande via bokade perioder.
            koppling.Uthyrning.Bokningsrad.Bokning.SenastAndradDatum = DateTime.UtcNow;

            await context.SaveChangesAsync();
            await transaction.CommitAsync();
        });
    }

    #endregion


}
