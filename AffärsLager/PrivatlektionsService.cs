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

// Inmatade personuppgifter för en deltagare i privatlektionen.
public sealed record PrivatlektionsDeltagareDTO
{
    public string Fornamn { get; init; } = string.Empty;

    public string Efternamn { get; init; } = string.Empty;

    public DateTime? Fodelsedatum { get; init; }
}

public sealed class PrivatlektionsService
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;
    private readonly InloggadAnvandare? _inloggadAnvandare;

    public PrivatlektionsService(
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

    // Återanvänder kundsökningen och lärarlistan från befintliga tjänster.
    public async Task<List<KundDTO>> HamtaKunderAsync(string? sokord = null)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravSkidskolebehorighetAsync(context);

        return await new KundService(_contextFactory, _inloggadAnvandare)
            .HämtaKunderAsync(sokord);
    }

    public Task<List<SkidlarareDTO>> HamtaAktivaLarareAsync()
    {
        return new SkidskoleService(_contextFactory, _inloggadAnvandare)
            .HamtaAktivaLarareAsync();
    }

    public Task<List<SkidskoleDeltagareDTO>> HamtaDeltagarlistaAsync(
        int tillfalleId)
    {
        return new SkidskoleService(_contextFactory, _inloggadAnvandare)
            .HamtaDeltagarlistaAsync(tillfalleId);
    }

    public async Task<List<SkidskoletillfalleDTO>> HamtaPrivattillfallenAsync(
        DateTime? datum = null)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravSkidskolebehorighetAsync(context);

        var query = context.Skidskoletillfalles
            .AsNoTracking()
            .Where(t => t.Typ == "PRIVAT");

        if (datum.HasValue)
        {
            DateTime dag = datum.Value.Date;

            query = query.Where(t =>
                t.StartDatumTid.Date == dag);
        }

        return await query
            .OrderBy(t => t.StartDatumTid)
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

    // PB-033: Bokar privatlektion, kundbokning och samtliga deltagare atomärt.
    public async Task<(bool Lyckades, string Meddelande, string Bokningsnummer)>
        BokaPrivatlektionAsync(
            DateTime datum,
            string pass,
            int skidlarareId,
            int kundId,
            int anvandareId,
            IReadOnlyList<PrivatlektionsDeltagareDTO> deltagare,
            int? befintligBokningId = null)
    {
        pass = (pass ?? string.Empty).Trim().ToUpperInvariant();

        if (pass != "FM" && pass != "EM")
        {
            return (false, "Välj FM eller EM.", "");
        }

        if (skidlarareId <= 0 || kundId <= 0 || anvandareId <= 0)
        {
            return (
                false,
                "Välj kund och skidlärare. En inloggad användare krävs.",
                "");
        }

        if (befintligBokningId.HasValue &&
            befintligBokningId.Value <= 0)
        {
            return (false, "Välj en giltig bokning.", "");
        }

        if (deltagare == null ||
            deltagare.Count < 1 ||
            deltagare.Count > 2 ||
            deltagare.Any(d => d == null))
        {
            return (
                false,
                "Privatlektionen måste ha en eller två deltagare.",
                "");
        }

        // Ta en kopia av inmatningen innan några asynkrona databasoperationer börjar.
        var personer = deltagare
            .Select(d => new PrivatlektionsDeltagareDTO
            {
                Fornamn = (d.Fornamn ?? string.Empty).Trim(),
                Efternamn = (d.Efternamn ?? string.Empty).Trim(),
                Fodelsedatum = d.Fodelsedatum?.Date
            })
            .ToArray();

        if (personer.Any(p =>
            string.IsNullOrWhiteSpace(p.Fornamn) ||
            string.IsNullOrWhiteSpace(p.Efternamn) ||
            p.Fornamn.Length > 100 ||
            p.Efternamn.Length > 100))
        {
            return (
                false,
                "Ange förnamn och efternamn för varje deltagare, högst 100 tecken vardera.",
                "");
        }

        if (personer.Any(p =>
            p.Fodelsedatum.HasValue &&
            p.Fodelsedatum.Value.Date > DateTime.Today))
        {
            return (
                false,
                "Födelsedatum får inte ligga i framtiden.",
                "");
        }

        DateTime dag = DateTime.SpecifyKind(
            datum.Date,
            DateTimeKind.Unspecified);

        if (dag.DayOfWeek == DayOfWeek.Saturday ||
            dag.DayOfWeek == DayOfWeek.Sunday)
        {
            return (
                false,
                "Privatlektioner bokas måndag till fredag.",
                "");
        }

        // Verksamhetens lokala tider: FM 08-12 eller EM 13-17.
        DateTime start = dag.AddHours(pass == "FM" ? 8 : 13);
        DateTime slut = start.AddHours(4);

        if (start <= DateTime.Now)
        {
            return (
                false,
                "Privatlektionen måste börja vid en framtida tidpunkt.",
                "");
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

                    if (start <= DateTime.Now)
                    {
                        return (
                            false,
                            "Privatlektionen måste börja vid en framtida tidpunkt.",
                            "");
                    }

                    bool aktivKund = await context.Kunds.AnyAsync(k =>
                        k.KundID == kundId &&
                        k.Aktiv);

                    if (!aktivKund)
                    {
                        return (
                            false,
                            "Kunden finns inte eller är inaktiv.",
                            "");
                    }

                    bool aktivPersonal = await context.Anvandares.AnyAsync(a =>
                        a.AnvandareID == anvandareId &&
                        a.Aktiv);

                    if (!aktivPersonal)
                    {
                        return (
                            false,
                            "Den inloggade användaren är inte aktiv.",
                            "");
                    }

                    bool aktivLarare = await context.Skidlarares.AnyAsync(l =>
                        l.SkidlarareID == skidlarareId &&
                        l.Aktiv);

                    if (!aktivLarare)
                    {
                        return (
                            false,
                            "Skidläraren finns inte eller är inaktiv.",
                            "");
                    }

                    Bokning? befintligBokning = null;

                    // PB-013: Kontrollera bokningen på nytt när sparningen sker.
                    if (befintligBokningId.HasValue)
                    {
                        befintligBokning = await context.Boknings
                            .Include(b => b.Betalningsplan)
                                .ThenInclude(p => p!.Betalningsposts)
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
                                "Bokningen måste ha en aktiv betalningsplan.",
                                "");
                        }

                        if (befintligBokning.Betalningsplan.Betalningsposts.Any())
                        {
                            return (
                                false,
                                "Bokningen har betalningsposter. " +
                                "Tillägg med betalningshantering stöds inte här ännu.",
                                "");
                        }
                    }

                    // Fem privatgrupper totalt per dag, för båda passen tillsammans.
                    int antalPrivatgrupper =
                        await context.Skidskoletillfalles.CountAsync(t =>
                            t.Typ == "PRIVAT" &&
                            t.Status != "INSTALLD" &&
                            t.StartDatumTid.Date == dag);

                    if (antalPrivatgrupper >= 5)
                    {
                        return (
                            false,
                            "Det finns redan fem privatgrupper på det valda datumet.",
                            "");
                    }

                    // Läraren får inte överlappa vare sig grupplektioner eller privatlektioner.
                    bool konflikt =
                        await context.Skidskoletillfalles.AnyAsync(t =>
                            t.SkidlarareID == skidlarareId &&
                            t.Status != "INSTALLD" &&
                            t.StartDatumTid < slut &&
                            t.SlutDatumTid > start);

                    if (konflikt)
                    {
                        return (
                            false,
                            "Skidläraren är redan tilldelad ett överlappande pass.",
                            "");
                    }

                    var artikel = await context.Artikels
                        .SingleOrDefaultAsync(a =>
                            a.Artikelkod == "SKID_PRIVAT" &&
                            a.Kategori == "SKIDSKOLA" &&
                            a.Aktiv);

                    if (artikel == null)
                    {
                        return (
                            false,
                            "En aktiv artikel med kod SKID_PRIVAT saknas.",
                            "");
                    }

                    DateOnly lektionsdatum = DateOnly.FromDateTime(dag);

                    int veckodag =
                        ((int)dag.DayOfWeek + 6) % 7 + 1;

                    int vecka = System.Globalization.ISOWeek.GetWeekOfYear(dag);
                    int antalPersoner = personer.Length;

                    var prisregler = await context.Prisregels
                        .Where(p =>
                            p.ArtikelID == artikel.ArtikelID &&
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
                                p.MinAntal.Value <= antalPersoner) &&
                            (!p.MaxAntal.HasValue ||
                                p.MaxAntal.Value >= antalPersoner))
                        .ToListAsync();

                    if (prisregler.Count != 1)
                    {
                        return (
                            false,
                            "Exakt en giltig privatlektionsprisregel måste finnas för datumet.",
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
                            "Flera kundrabatter är giltiga för lektionen. " +
                            "Kontrollera kundens rabattavtal.",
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

                    // Prisregeln gäller per person för hela fyratimmarslektionen.
                    decimal rabattPerPerson = decimal.Round(
                        prisregel.Belopp * rabattProcent / 100m,
                        2,
                        MidpointRounding.AwayFromZero);

                    decimal totalbelopp =
                        (prisregel.Belopp - rabattPerPerson) * antalPersoner;

                    DateTime nu = DateTime.UtcNow;
                    Bokning bokning;

                    if (befintligBokning != null)
                    {
                        bokning = befintligBokning;

                        // PB-013: Lägg till priset utan att ändra tidigare poster.
                        bokning.Betalningsplan!.Totalbelopp += totalbelopp;
                        bokning.SenastAndradDatum = nu;

                        context.Entry(bokning)
                            .Property(b => b.SenastAndradDatum)
                            .IsModified = true;
                    }
                    else
                    {
                        string? nyttBokningsnummer =
                            await HamtaNastaBokningsnummerAsync(context);

                        if (nyttBokningsnummer == null)
                        {
                            return (
                                false,
                                "Bokningsnummerserien är slut.",
                                "");
                        }

                        bokning = new Bokning
                        {
                            Bokningsnummer = nyttBokningsnummer,
                            KundID = kundId,
                            SkapadAvAnvandareID = anvandareId,
                            SkapadDatum = nu,
                            SenastAndradDatum = nu,
                            Bokningsstatus = "BEKRAFTAD",
                            Avbestallningsskydd = false,
                            Kommentar = "Privatlektion, fyra timmar",
                            Betalningsplan = new Betalningsplan
                            {
                                Totalbelopp = totalbelopp,
                                SkapadDatum = nu,
                                Status = "AKTIV"
                            }
                        };

                        context.Boknings.Add(bokning);
                    }

                    var tillfalle = new Skidskoletillfalle
                    {
                        SkidlarareID = skidlarareId,
                        ArtikelID = artikel.ArtikelID,
                        StartDatumTid = start,
                        SlutDatumTid = slut,
                        Typ = "PRIVAT",
                        Niva = "PRIVAT",
                        MaxDeltagare = 2,
                        Status = antalPersoner == 2
                            ? "FULLBOKAD"
                            : "PLANERAD"
                    };

                    foreach (var person in personer)
                    {
                        var registreradDeltagare = new Deltagare
                        {
                            Bokning = bokning,
                            Fornamn = person.Fornamn,
                            Efternamn = person.Efternamn,
                            Fodelsedatum = person.Fodelsedatum.HasValue
                                ? DateOnly.FromDateTime(
                                    person.Fodelsedatum.Value)
                                : null
                        };

                        var rad = new Bokningsrad
                        {
                            Bokning = bokning,
                            ArtikelID = artikel.ArtikelID,
                            PrisregelID = prisregel.PrisregelID,
                            Radtyp = "SKIDSKOLA",
                            Beskrivning =
                                $"Privatlektion {start:yyyy-MM-dd HH:mm} - " +
                                $"{person.Fornamn} {person.Efternamn}",
                            Antal = 1,
                            Enhetspris = prisregel.Belopp,
                            MomsProcent = artikel.MomsProcent,
                            RabattProcent = rabattProcent,
                            RabattBelopp = rabattPerPerson,
                            PrisRegistreratDatum = nu,
                            Status = "AKTIV"
                        };

                        bokning.Deltagares.Add(registreradDeltagare);
                        bokning.Bokningsrads.Add(rad);

                        tillfalle.Skidskoledeltagandes.Add(
                            new Skidskoledeltagande
                            {
                                Skidskoletillfalle = tillfalle,
                                Deltagare = registreradDeltagare,
                                Bokningsrad = rad,
                                Status = "BOKAD"
                            });
                    }

                    context.Skidskoletillfalles.Add(tillfalle);

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return (
                        true,
                        $"Privatlektion {dag:yyyy-MM-dd}, {pass}, " +
                        $"har bokats för {antalPersoner} deltagare. " +
                        $"Bokning {bokning.Bokningsnummer}. " +
                        $"Tillagt belopp: {totalbelopp:N2} kr. " +
                        $"Bokningens totalbelopp: " +
                        $"{bokning.Betalningsplan!.Totalbelopp:N2} kr.",
                        bokning.Bokningsnummer);
                });
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Bokningen eller uppgifterna har ändrats. " +
                "Uppdatera listan och försök igen.",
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
                "Privatlektionen kunde inte bokas. " +
                "Uppdatera listan och kontrollera uppgifterna.",
                "");
        }
    }

    // Hämtar hela privatlektionens underlag inför ändring.
    public async Task<PrivatlektionsAndringDTO> HamtaAndringsunderlagAsync(
        int bokningId,
        int bokningsradId)
    {
        if (bokningId <= 0 || bokningsradId <= 0)
        {
            throw new ArgumentException(
                "Välj en bokning och en privatlektionspost.");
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
                .ThenInclude(d => d.Skidskoletillfalle)
            .SingleOrDefaultAsync(r =>
                r.BokningID == bokningId &&
                r.BokningsradID == bokningsradId &&
                r.Radtyp == "SKIDSKOLA");

        if (rad == null ||
            rad.Status != "AKTIV" ||
            rad.Skidskoledeltagandes.Count != 1)
        {
            throw new InvalidOperationException(
                "En aktiv privatlektionspost kunde inte hittas.");
        }

        var bokning = rad.Bokning;

        if (bokning.Bokningsstatus != "UTKAST" &&
            bokning.Bokningsstatus != "PRELIMINAR" &&
            bokning.Bokningsstatus != "BEKRAFTAD" &&
            bokning.Bokningsstatus != "INCHECKAD")
        {
            throw new InvalidOperationException(
                "Privatlektionen kan inte ändras i bokningens nuvarande status.");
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
                "Ändring med betalningshantering stöds inte här ännu.");
        }

        var valdRegistrering = rad.Skidskoledeltagandes.Single();
        var tillfalle = valdRegistrering.Skidskoletillfalle;

        if (valdRegistrering.Status != "BOKAD" ||
            tillfalle.Typ != "PRIVAT" ||
            tillfalle.Niva != "PRIVAT" ||
            tillfalle.StartDatumTid <= DateTime.Now ||
            (tillfalle.Status != "PLANERAD" &&
             tillfalle.Status != "FULLBOKAD"))
        {
            throw new InvalidOperationException(
                "Endast framtida, öppna privatlektioner " +
                "med bokade deltagare kan ändras här.");
        }

        // Läs alla kvarvarande deltagare, inte bara den markerade personen.
        var deltaganden = await context.Skidskoledeltagandes
            .AsNoTracking()
            .Include(d => d.Deltagare)
            .Include(d => d.Bokningsrad)
            .Where(d =>
                d.SkidskoletillfalleID == tillfalle.SkidskoletillfalleID &&
                d.Status != "AVBOKAD" &&
                d.Bokningsrad.Status != "AVBOKAD" &&
                d.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD")
            .OrderBy(d => d.Deltagare.Efternamn)
            .ThenBy(d => d.Deltagare.Fornamn)
            .ThenBy(d => d.SkidskoledeltagandeID)
            .ToListAsync();

        int kapacitet = Math.Min(2, (int)tillfalle.MaxDeltagare);

        if (deltaganden.Count < 1 ||
            deltaganden.Count > 2 ||
            deltaganden.Count > kapacitet)
        {
            throw new InvalidOperationException(
                "Privatlektionen måste ha en eller två giltiga deltagare.");
        }

        if (deltaganden.Any(d =>
            d.Status != "BOKAD" ||
            d.Bokningsrad.Status != "AKTIV" ||
            d.Bokningsrad.Radtyp != "SKIDSKOLA" ||
            d.Bokningsrad.Antal != 1m ||
            d.Bokningsrad.BokningID != bokningId ||
            d.Deltagare.BokningID != bokningId))
        {
            throw new InvalidOperationException(
                "Samtliga kvarvarande deltagare måste vara bokade " +
                "med egna aktiva poster under samma kundbokning.");
        }

        if (deltaganden
            .Select(d => d.BokningsradID)
            .Distinct()
            .Count() != deltaganden.Count)
        {
            throw new InvalidOperationException(
                "Varje deltagare måste ha en egen bokningsrad.");
        }

        return new PrivatlektionsAndringDTO
        {
            BokningID = bokning.BokningID,
            BokningsradID = rad.BokningsradID,
            SkidskoletillfalleID = tillfalle.SkidskoletillfalleID,
            SkidlarareID = tillfalle.SkidlarareID,
            Bokningsnummer = bokning.Bokningsnummer,
            StartDatumTid = tillfalle.StartDatumTid,
            SlutDatumTid = tillfalle.SlutDatumTid,

            Deltagarnamn = deltaganden
                .Select(d =>
                    $"{d.Deltagare.Fornamn} {d.Deltagare.Efternamn}")
                .ToArray(),

            Lektionsbelopp = deltaganden.Sum(d =>
                d.Bokningsrad.Antal * d.Bokningsrad.Enhetspris -
                d.Bokningsrad.RabattBelopp),

            RowVersion = rad.RowVersion.ToArray(),
            TillfalleRowVersion = tillfalle.RowVersion.ToArray()
        };
    }

    // Ändrar datum, pass eller lärare för hela den framtida privatlektionen.
    public async Task<(bool Lyckades, string Meddelande)>
        UppdateraPrivatlektionAsync(
            int bokningId,
            int bokningsradId,
            DateTime datum,
            string pass,
            int skidlarareId,
            byte[] rowVersion,
            byte[] tillfalleRowVersion)
    {
        pass = (pass ?? string.Empty).Trim().ToUpperInvariant();

        if (bokningId <= 0 ||
            bokningsradId <= 0 ||
            skidlarareId <= 0)
        {
            return (
                false,
                "Välj en bokning, privatlektionspost och skidlärare.");
        }

        if (pass != "FM" && pass != "EM")
        {
            return (false, "Välj FM eller EM.");
        }

        if (rowVersion == null ||
            rowVersion.Length == 0 ||
            tillfalleRowVersion == null ||
            tillfalleRowVersion.Length == 0)
        {
            return (
                false,
                "Postens eller lektionens version saknas. Öppna posten igen.");
        }

        byte[] forvantadRadversion = rowVersion.ToArray();
        byte[] forvantadTillfallesversion = tillfalleRowVersion.ToArray();

        DateTime dag = DateTime.SpecifyKind(
            datum.Date,
            DateTimeKind.Unspecified);

        if (dag.DayOfWeek == DayOfWeek.Saturday ||
            dag.DayOfWeek == DayOfWeek.Sunday)
        {
            return (
                false,
                "Privatlektioner bokas måndag till fredag.");
        }

        DateTime start = dag.AddHours(pass == "FM" ? 8 : 13);
        DateTime slut = start.AddHours(4);

        if (start <= DateTime.Now)
        {
            return (
                false,
                "Privatlektionen måste börja vid en framtida tidpunkt.");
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

                    var bokning = await context.Boknings
                    .Include(b => b.Kund)
                    .Include(b => b.Betalningsplan)
                        .ThenInclude(p => p!.Betalningsposts)
                    .SingleOrDefaultAsync(b => b.BokningID == bokningId);

                    if (bokning == null)
                    {
                        return (false, "Bokningen hittades inte.");
                    }

                    if (bokning.Bokningsstatus != "UTKAST" &&
                    bokning.Bokningsstatus != "PRELIMINAR" &&
                    bokning.Bokningsstatus != "BEKRAFTAD" &&
                    bokning.Bokningsstatus != "INCHECKAD")
                    {
                        return (
                        false,
                        "Privatlektionen kan inte ändras i bokningens nuvarande status.");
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
                        "Ändring med betalningshantering stöds inte här ännu.");
                    }

                    var valdRad = await context.Bokningsrads
                    .Include(r => r.Skidskoledeltagandes)
                        .ThenInclude(d => d.Skidskoletillfalle)
                    .SingleOrDefaultAsync(r =>
                        r.BokningsradID == bokningsradId &&
                        r.BokningID == bokningId);

                    if (valdRad == null ||
                    valdRad.Status != "AKTIV" ||
                    valdRad.Radtyp != "SKIDSKOLA" ||
                    valdRad.Skidskoledeltagandes.Count != 1)
                    {
                        return (
                        false,
                        "En aktiv privatlektionspost kunde inte hittas.");
                    }

                    if (!valdRad.RowVersion.SequenceEqual(forvantadRadversion))
                    {
                        return (
                        false,
                        "Posten har ändrats. Uppdatera och öppna den igen.");
                    }

                    var valdRegistrering =
                    valdRad.Skidskoledeltagandes.Single();

                    var tillfalle = valdRegistrering.Skidskoletillfalle;

                    if (valdRegistrering.Status != "BOKAD" ||
                    tillfalle.Typ != "PRIVAT" ||
                    tillfalle.Niva != "PRIVAT" ||
                    (tillfalle.Status != "PLANERAD" &&
                     tillfalle.Status != "FULLBOKAD") ||
                    tillfalle.StartDatumTid <= DateTime.Now)
                    {
                        return (
                        false,
                        "Endast framtida, öppna privatlektioner med bokade " +
                        "deltagare kan ändras här.");
                    }

                    if (!tillfalle.RowVersion.SequenceEqual(
                    forvantadTillfallesversion))
                    {
                        return (
                        false,
                        "Privatlektionen eller deltagarlistan har ändrats. " +
                        "Öppna posten igen.");
                    }

                    if (start <= DateTime.Now)
                    {
                        return (
                        false,
                        "Privatlektionen måste börja vid en framtida tidpunkt.");
                    }

                    if (tillfalle.StartDatumTid == start &&
                    tillfalle.SlutDatumTid == slut &&
                    tillfalle.SkidlarareID == skidlarareId)
                    {
                        return (
                        false,
                        "Välj ett annat datum, pass eller en annan lärare.");
                    }

                    // Endast kvarvarande deltagare följer med till det nya passet.
                    var aktivaDeltaganden = await context.Skidskoledeltagandes
                    .Include(d => d.Deltagare)
                    .Include(d => d.Bokningsrad)
                    .Where(d =>
                        d.SkidskoletillfalleID ==
                            tillfalle.SkidskoletillfalleID &&
                        d.Status != "AVBOKAD" &&
                        d.Bokningsrad.Status != "AVBOKAD" &&
                        d.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD")
                    .ToListAsync();

                    int antalPersoner = aktivaDeltaganden.Count;
                    int kapacitet = Math.Min(2, (int)tillfalle.MaxDeltagare);

                    if (antalPersoner < 1 ||
                    antalPersoner > 2 ||
                    antalPersoner > kapacitet)
                    {
                        return (
                        false,
                        "Privatlektionen måste ha en eller två giltiga deltagare.");
                    }

                    if (aktivaDeltaganden.Any(d =>
                    d.Status != "BOKAD" ||
                    d.Bokningsrad.Status != "AKTIV" ||
                    d.Bokningsrad.Radtyp != "SKIDSKOLA" ||
                    d.Bokningsrad.Antal != 1m ||
                    d.Bokningsrad.BokningID != bokningId ||
                    d.Deltagare.BokningID != bokningId))
                    {
                        return (
                        false,
                        "Samtliga kvarvarande deltagare måste vara bokade " +
                        "med egna aktiva poster under samma kundbokning.");
                    }

                    var aktivaRader = aktivaDeltaganden
                    .Select(d => d.Bokningsrad)
                    .Distinct()
                    .ToList();

                    if (aktivaRader.Count != antalPersoner)
                    {
                        return (
                        false,
                        "Varje deltagare måste ha en egen bokningsrad.");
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

                    // Den egna privatlektionen ska inte räknas som en sjätte grupp.
                    int andraPrivatgrupper =
                    await context.Skidskoletillfalles.CountAsync(t =>
                        t.SkidskoletillfalleID !=
                            tillfalle.SkidskoletillfalleID &&
                        t.Typ == "PRIVAT" &&
                        t.Status != "INSTALLD" &&
                        t.StartDatumTid.Date == dag);

                    if (andraPrivatgrupper >= 5)
                    {
                        return (
                        false,
                        "Det finns redan fem andra privatgrupper på det valda datumet.");
                    }

                    // Kontrollera grupp- och privatlektioner, men inte det egna tillfället.
                    bool lararkonflikt =
                    await context.Skidskoletillfalles.AnyAsync(t =>
                        t.SkidskoletillfalleID !=
                            tillfalle.SkidskoletillfalleID &&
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

                    var artikel = await context.Artikels
                    .SingleOrDefaultAsync(a =>
                        a.Artikelkod == "SKID_PRIVAT" &&
                        a.Kategori == "SKIDSKOLA" &&
                        a.Aktiv);

                    if (artikel == null)
                    {
                        return (
                        false,
                        "En aktiv artikel med kod SKID_PRIVAT saknas.");
                    }

                    DateOnly lektionsdatum = DateOnly.FromDateTime(dag);

                    int veckodag =
                    ((int)dag.DayOfWeek + 6) % 7 + 1;

                    int vecka = System.Globalization.ISOWeek.GetWeekOfYear(dag);

                    var prisregler = await context.Prisregels
                    .Where(p =>
                        p.ArtikelID == artikel.ArtikelID &&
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
                            p.MinAntal.Value <= antalPersoner) &&
                        (!p.MaxAntal.HasValue ||
                            p.MaxAntal.Value >= antalPersoner))
                    .ToListAsync();

                    if (prisregler.Count != 1)
                    {
                        return (
                        false,
                        "Exakt en giltig privatlektionsprisregel måste finnas " +
                        "för det nya datumet.");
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

                    decimal rabattPerPerson = decimal.Round(
                    prisregel.Belopp * rabattProcent / 100m,
                    2,
                    MidpointRounding.AwayFromZero);

                    decimal nyttLektionsbelopp =
                    (prisregel.Belopp - rabattPerPerson) * antalPersoner;

                    int[] berordaRadId = aktivaRader
                    .Select(r => r.BokningsradID)
                    .ToArray();

                    // Övriga tjänster, även andra privatlektioner, ska behållas.
                    decimal ovrigaAktivaBelopp =
                    await context.Bokningsrads
                        .Where(r =>
                            r.BokningID == bokningId &&
                            r.Status == "AKTIV" &&
                            !berordaRadId.Contains(r.BokningsradID))
                        .SumAsync(r =>
                            (decimal?)(
                                r.Antal * r.Enhetspris - r.RabattBelopp))
                    ?? 0m;

                    tillfalle.SkidlarareID = skidlarareId;
                    tillfalle.ArtikelID = artikel.ArtikelID;
                    tillfalle.StartDatumTid = start;
                    tillfalle.SlutDatumTid = slut;
                    tillfalle.Status = antalPersoner >= kapacitet
                    ? "FULLBOKAD"
                    : "PLANERAD";

                    context.Entry(tillfalle)
                    .Property(t => t.RowVersion)
                    .OriginalValue = forvantadTillfallesversion;

                    DateTime sparadTid = DateTime.UtcNow;

                    foreach (var deltagande in aktivaDeltaganden)
                    {
                        var rad = deltagande.Bokningsrad;
                        var person = deltagande.Deltagare;

                        rad.ArtikelID = artikel.ArtikelID;
                        rad.PrisregelID = prisregel.PrisregelID;
                        rad.Beskrivning =
                        $"Privatlektion {start:yyyy-MM-dd HH:mm} - " +
                        $"{person.Fornamn} {person.Efternamn}";
                        rad.Antal = 1m;
                        rad.Enhetspris = prisregel.Belopp;
                        rad.MomsProcent = artikel.MomsProcent;
                        rad.RabattProcent = rabattProcent;
                        rad.RabattBelopp = rabattPerPerson;
                        rad.PrisRegistreratDatum = sparadTid;
                    }

                    context.Entry(valdRad)
                    .Property(r => r.RowVersion)
                    .OriginalValue = forvantadRadversion;

                    // Befintlig struktur lagrar skyddets avgift utanför bokningsraderna.
                    decimal skyddsavgift =
                    bokning.Avbestallningsskydd ? 300m : 0m;

                    betalningsplan.Totalbelopp =
                    ovrigaAktivaBelopp + nyttLektionsbelopp + skyddsavgift;

                    bokning.SenastAndradDatum = sparadTid;

                    context.Entry(bokning)
                    .Property(b => b.SenastAndradDatum)
                    .IsModified = true;

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return (
                    true,
                    $"Privatlektionen har ändrats till {dag:yyyy-MM-dd}, {pass}, " +
                    $"för {antalPersoner} deltagare. " +
                    $"Bokning {bokning.Bokningsnummer}. " +
                    $"Privatlektionens belopp: {nyttLektionsbelopp:N2} kr. " +
                    $"Bokningens totalbelopp: {betalningsplan.Totalbelopp:N2} kr.");
                });
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Bokningen, privatlektionen eller en deltagarpost har ändrats. " +
                "Uppdatera och öppna posten igen.");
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
                "Privatlektionen kunde inte ändras. " +
                "Uppdatera listan och kontrollera uppgifterna.");
        }
    }

    // Anropas inom bokningstransaktionen och behåller det befintliga B0001-formatet.
    private static async Task<string?> HamtaNastaBokningsnummerAsync(
        SkiCenterDbContext context)
    {
        var nummerLista = await context.Boknings
            .Select(b => b.Bokningsnummer)
            .ToListAsync();

        int senasteNummer = 0;

        foreach (string nummer in nummerLista)
        {
            if (nummer.StartsWith(
                    "B",
                    StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(nummer.AsSpan(1), out int tal))
            {
                senasteNummer = Math.Max(senasteNummer, tal);
            }
        }

        return senasteNummer == int.MaxValue
            ? null
            : $"B{senasteNummer + 1:D4}";
    }
}