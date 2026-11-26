using DataLager;
using EntitetsLager.Database;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

#region DTO-klasser

public record BokningKundDTO
{
    public int KundID { get; init; }
    public string Kundnummer { get; init; } = string.Empty;
    public string Namn { get; init; } = string.Empty;
    public string Epost { get; init; } = string.Empty;
    public decimal RabattProcent { get; init; }
}

public record LedigtBoendeDTO
{
    public int BoendeenhetID { get; init; }
    public string Enhetskod { get; init; } = string.Empty;
    public string BoendetypNamn { get; init; } = string.Empty;
    public int AntalBaddar { get; init; }
    public decimal Dygnspris { get; init; }
    public int ArtikelID { get; init; }
}

public record BokningLystDTO
{
    public int BokningID { get; init; }
    public string Bokningsnummer { get; init; } = string.Empty;
    public int KundID { get; init; }
    public int BoendeenhetID { get; init; }
    public string KundNamn { get; init; } = string.Empty;
    public string BoendeInfo { get; init; }
        = string.Empty;
    public DateTime? FranDatum { get; init; }
    public DateTime? TillDatum { get; init; }
    public decimal Totalbelopp { get; init; }
    public bool Avbestallningsskydd { get; init; }
    public string Status { get; init; } = string.Empty;
    public string Kommentar { get; init; } = string.Empty;

    public string Betalstatus { get; init; } = "UPPGIFTER SAKNAS";

    public decimal? KvarAttBetala { get; init; }

    // PB-021: Faktisk incheckningsstatus för receptionen
    public string Incheckningsstatus { get; init; } = "EJ INCHECKAD";
}

// PB-015  DTO för att returnera resultatet av tillgänglighetskontroll och alternativa boenden

public record BoendeTillganglighetResultatDTO
{
    public bool ArLedigt { get; init; }
    public string OnskatEnhetskod { get; init; } = string.Empty;
    public List<LedigtBoendeDTO> AlternativaBoenden { get; init; } = new();
}

#endregion



// PB-015  Serviceklass för bokningar och boendereservationer
public partial class BokningsService
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;

    //EmailService för PB-019 -bekräftelser
    private readonly EmailService _emailService;


    public BokningsService(
        IDbContextFactory<SkiCenterDbContext> contextFactory,
        EmailService emailService,
        InloggadAnvandare? anvandare = null)
    {
        _contextFactory = contextFactory;
        _emailService = emailService;
        _inloggadAnvandare = anvandare;
    }

    #region Hämta kunder

    public async Task<List<BokningKundDTO>> HämtaKunderAsync(
        string? sökord = null)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        if (!await HarBehorighetAsync(context, Behorighet.LasaKunder))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet för denna bokningsåtgärd.");
        }

        var query = context.Kunds
            .AsNoTracking()
            .Include(k => k.Privatkund)
            .Include(k => k.Foretagskund)
            .Include(k => k.Kundrabatts)
            .Where(k => k.Aktiv);

        if (!string.IsNullOrWhiteSpace(sökord))
        {
            string text = sökord.Trim().ToLower();

            query = query.Where(k =>
                k.Kundnummer.ToLower().Contains(text) ||
                (k.Privatkund != null &&
                    (k.Privatkund.Fornamn.ToLower().Contains(text) ||
                     k.Privatkund.Efternamn.ToLower().Contains(text))) ||
                (k.Foretagskund != null &&
                    k.Foretagskund.Foretagsnamn
                        .ToLower()
                        .Contains(text)));
        }

        var kunder = await query
            .OrderBy(k => k.Kundnummer)
            .ToListAsync();

        DateTime nu = DateTime.UtcNow;

        var kundIds = query.Select(k => k.KundID);

        // PB-037: Första faktiska utcheckningen startar rabattperioden.
        var forstaUtcheckningar = await context.Boendereservations
            .AsNoTracking()
            .Where(r =>
                r.UtcheckningsDatumTid.HasValue &&
                r.Status != "AVBOKAD" &&
                r.Bokningsrad.Status != "AVBOKAD" &&
                r.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD" &&
                r.Bokningsrad.Bokning.Kund.Kundtyp == "P" &&
                kundIds.Contains(r.Bokningsrad.Bokning.KundID))
            .GroupBy(r => r.Bokningsrad.Bokning.KundID)
            .Select(grupp => new
            {
                KundID = grupp.Key,
                Datum = grupp.Min(r => r.UtcheckningsDatumTid)
            })
            .ToDictionaryAsync(x => x.KundID, x => x.Datum);

        return kunder.Select(k =>
        {
            DateTime? forstaUtcheckning =
                forstaUtcheckningar.TryGetValue(k.KundID, out var datum)
                    ? datum
                    : null;

            return new BokningKundDTO
            {
                KundID = k.KundID,
                Kundnummer = k.Kundnummer,
                Namn = k.Kundtyp == "P"
                    ? $"{k.Privatkund?.Fornamn} {k.Privatkund?.Efternamn}".Trim()
                    : k.Foretagskund?.Foretagsnamn ?? "Företag",
                Epost = k.Epost ?? string.Empty,
                RabattProcent = BeräknaRabattProcent(
                    k,
                    nu,
                    forstaUtcheckning)
            };
        }).ToList();
    }

    #endregion

    #region Hämta lediga boenden

    public async Task<List<LedigtBoendeDTO>> HämtaLedigaBoendenAsync(
        DateTime frånDatum,
        DateTime tillDatum,
        int? exkluderaBokningId = null)
    {
        if (frånDatum >= tillDatum)
        {
            return new List<LedigtBoendeDTO>();
        }

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        if (!await HarBehorighetAsync(context, Behorighet.HanteraBoendebokningar))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet för denna bokningsåtgärd.");
        }

        //  PB-015  Om vi ombokar en befintlig bokning exkluderar vi den från krockkontrollen 
        var reservationQuery = context.Boendereservations.AsQueryable();
        if (exkluderaBokningId.HasValue)
        {
            reservationQuery = reservationQuery.Where(r => r.Bokningsrad!.BokningID != exkluderaBokningId.Value);
        }

        // Hittar boendeenheter som redan är bokade under samma period
        var upptagnaEnhetsID = await reservationQuery
            .Where(r => r.Status != "AVBOKAD" &&
                        r.FranDatumTid < tillDatum &&
                        r.TillDatumTid > frånDatum)
            .Select(r => r.BoendeenhetID)
            .Distinct()
            .ToListAsync();

        var lediga = await context.Boendeenhets
            .AsNoTracking()
            .Include(b => b.Boendetyp)
                .ThenInclude(bt => bt.Artikel)
                    .ThenInclude(a => a.Prisregels)
            .Where(b =>
                b.Aktiv &&
                !upptagnaEnhetsID.Contains(b.BoendeenhetID))
            .OrderBy(b => b.Enhetskod)
            .ToListAsync();

        return lediga.Where(b => b.Boendetyp.Aktiv && b.Boendetyp.Artikel.Aktiv &&
            BoendePrisval.Valj(b.Boendetyp.Artikel.Prisregels, frånDatum) != null).Select(b =>
            {
                var prisregel = BoendePrisval.Valj(
                    b.Boendetyp.Artikel.Prisregels, frånDatum);

                return new LedigtBoendeDTO
                {
                    BoendeenhetID = b.BoendeenhetID,
                    Enhetskod = b.Enhetskod,
                    BoendetypNamn = b.Boendetyp.Namn,
                    AntalBaddar = b.Boendetyp.Kapacitet ?? 0,
                    Dygnspris = prisregel?.Belopp ?? 0m,
                    ArtikelID = b.Boendetyp.ArtikelID
                };
            }).ToList();
    }

    #endregion

    #region Skapa boendebokning

    public async Task<(
        bool Lyckades,
        string Meddelande,
        string Bokningsnummer)> SkapaBokningAsync(
            int kundId,
            int boendeenhetId,
            DateTime frånDatum,
            DateTime tillDatum,
            bool avbeställningsskydd,
            int antalGäster = 1,
            string? kommentar = null)
    {
        if (frånDatum >= tillDatum)
        {
            return (false, "Slutdatum måste vara efter startdatum.", "");
        }

        if (antalGäster < 1)
        {
            return (false, "Antal gäster måste vara minst 1.", "");
        }

        int antalNätter = (tillDatum - frånDatum).Days;

        if (antalNätter < 1)
        {
            return (false, "Bokningen måste vara minst en natt.", "");
        }

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        if (!await HarBehorighetAsync(context, Behorighet.HanteraBoendebokningar))
            return (false, "Du saknar behörighet att skapa boendebokningar.", "");


        var anställd = await context.Anvandares
            .FirstOrDefaultAsync(a => a.AnvandareID == _inloggadAnvandare!.AnvandareID && a.Aktiv);

        if (anställd is null)
        {
            return (false, "Ingen aktiv personal kunde hittas.", "");
        }

        bool upptagen = await context.Boendereservations
            .AnyAsync(r =>
                r.BoendeenhetID == boendeenhetId &&
                r.Status != "AVBOKAD" &&
                r.FranDatumTid < tillDatum &&
                r.TillDatumTid > frånDatum);

        if (upptagen)
        {
            return (
                false,
                "Det valda boendet är redan bokat under perioden.",
                "");
        }

        var enhet = await context.Boendeenhets
            .Include(b => b.Boendetyp)
                .ThenInclude(bt => bt.Artikel)
                    .ThenInclude(a => a.Prisregels)
            .FirstOrDefaultAsync(b =>
                b.BoendeenhetID == boendeenhetId && b.Aktiv);

        if (enhet is null || !enhet.Boendetyp.Aktiv || !enhet.Boendetyp.Artikel.Aktiv)
        {
            return (false, "Vald boendeenhet finns inte eller är inaktiv.", "");
        }

        if (antalGäster > enhet.Boendetyp.Kapacitet)
        {
            return (
                false,
                "Antalet gäster överstiger boendets kapacitet.",
                "");
        }

        var kund = await context.Kunds
            .Include(k => k.Kundrabatts)
            .FirstOrDefaultAsync(k =>
                k.KundID == kundId && k.Aktiv);

        if (kund is null)
        {
            return (false, "Kunden hittades inte eller är inaktiv.", "");
        }

        DateTime nu = DateTime.UtcNow;
        decimal rabattProcent = await BeräknaRabattProcentAsync(
            context, kund, nu);

        if (rabattProcent < 0m || rabattProcent > 100m)
        {
            return (false, "Kundens rabatt måste vara mellan 0 och 100 procent.", "");
        }

        var prisregel = BoendePrisval.Valj(
            enhet.Boendetyp.Artikel.Prisregels, frånDatum);

        if (prisregel == null)
            return (false, "Det saknas ett giltigt boendepris för ankomstdatumet. Kontakta administratören.", "");

        decimal dygnspris = prisregel.Belopp;
        decimal bruttoBelopp = dygnspris * antalNätter;
        decimal rabattBelopp = decimal.Round(
            bruttoBelopp * rabattProcent / 100m,
            2,
            MidpointRounding.AwayFromZero);
        decimal tillvalBelopp = avbeställningsskydd ? 300m : 0m;
        decimal totalbelopp =
            bruttoBelopp - rabattBelopp + tillvalBelopp;

        int antalBokningar = await context.Boknings.CountAsync();
        string nyttBokningsnummer = $"B{(antalBokningar + 1):D4}";

        var bokning = new Bokning
        {
            Bokningsnummer = nyttBokningsnummer,
            KundID = kundId,
            SkapadAvAnvandareID = anställd.AnvandareID,
            SkapadDatum = nu,
            SenastAndradDatum = nu,
            Bokningsstatus = "BEKRAFTAD",
            Avbestallningsskydd = avbeställningsskydd,
            Kommentar = kommentar
        };

        var bokningsrad = new Bokningsrad
        {
            ArtikelID = enhet.Boendetyp.ArtikelID,
            PrisregelID = prisregel?.PrisregelID,
            Radtyp = "BOENDE",
            Beskrivning =
                $"{enhet.Boendetyp.Namn} ({enhet.Enhetskod}) " +
                $"- {antalNätter} nätter",
            Antal = antalNätter,
            Enhetspris = dygnspris,
            MomsProcent = enhet.Boendetyp.Artikel.MomsProcent,
            RabattProcent = rabattProcent,
            RabattBelopp = rabattBelopp,
            PrisRegistreratDatum = nu,
            Status = "AKTIV",

            Boendereservation = new Boendereservation
            {
                BoendeenhetID = boendeenhetId,
                FranDatumTid = frånDatum,
                TillDatumTid = tillDatum,
                AntalGaster = antalGäster,
                Status = "RESERVERAD"
            }
        };

        bokning.Bokningsrads.Add(bokningsrad);

        bokning.Betalningsplan = new Betalningsplan
        {
            Totalbelopp = totalbelopp,
            SkapadDatum = nu,
            Status = "AKTIV"
        };

        context.Boknings.Add(bokning);
        await context.SaveChangesAsync();

        // Generera och spara bekräftelse för PB-019 

        await _emailService.SendBokningsbekraftelseAsync(
            nyttBokningsnummer,
            kund.Kundnummer,
            kund.Epost ?? "saknas@kund.se",
            enhet.Boendetyp.Namn,
            enhet.Enhetskod,
            frånDatum,
            tillDatum,
            antalNätter,
            antalGäster,
            avbeställningsskydd,
            kommentar,
            dygnspris,
            bruttoBelopp,
            rabattProcent,
            rabattBelopp,
            totalbelopp);

        return (
            true,
            $"Bokning {nyttBokningsnummer} har skapats!",
            nyttBokningsnummer);
    }

    // PB-015  Omboka/Uppdatera en befintlig bokning med nya datum/boende och priser
    public async Task<(bool Lyckades, string Meddelande)> UppdateraBokningAsync(
        int bokningId,
        int kundId,
        int boendeenhetId,
        DateTime frånDatum,
        DateTime tillDatum,
        bool avbeställningsskydd,
        int antalGäster = 1,
        string? kommentar = null)
    {
        if (bokningId <= 0 || kundId <= 0 || boendeenhetId <= 0)
        {
            return (false, "Välj en giltig bokning, kund och boendeenhet.");
        }

        if (frånDatum >= tillDatum)
        {
            return (false, "Slutdatum måste vara efter startdatum.");
        }

        int antalNätter = (tillDatum - frånDatum).Days;

        if (antalNätter <= 0)
        {
            return (false, "Bokningen måste vara minst 1 natt.");
        }

        if (antalGäster < 1)
        {
            return (false, "Antal gäster måste vara minst 1.");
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

                    // PB-013 Läsning, tillgänglighetskontroll och sparning hör ihop
                    await using var transaction =
                    await context.Database.BeginTransactionAsync(
                        System.Data.IsolationLevel.Serializable);

                    if (!await HarBehorighetAsync(context, Behorighet.HanteraBoendebokningar))
                        return (false, "Du saknar behörighet att ändra eller avboka hela bokningen.");


                    var bokning = await context.Boknings
                    .Include(b => b.Bokningsrads)
                        .ThenInclude(br => br.Boendereservation)
                    .Include(b => b.Betalningsplan)
                    .FirstOrDefaultAsync(b => b.BokningID == bokningId);

                    if (bokning == null)
                    {
                        return (false, "Bokningen hittades inte.");
                    }

                    if (bokning.KundID != kundId)
                    {
                        return (
                        false,
                        "Kunden får inte bytas vid ombokning. " +
                        "Bokningens tjänster ska tillhöra samma kund.");
                    }

                    if (bokning.Bokningsstatus != "UTKAST" &&
                    bokning.Bokningsstatus != "PRELIMINAR" &&
                    bokning.Bokningsstatus != "BEKRAFTAD")
                    {
                        return (
                        false,
                        "Boendet kan inte ombokas i bokningens nuvarande status.");
                    }

                    var betalningsplan = bokning.Betalningsplan;

                    if (betalningsplan == null ||
                    betalningsplan.Status != "AKTIV")
                    {
                        return (
                        false,
                        "Bokningen måste ha en aktiv betalningsplan för att ombokas.");
                    }

                    var boenderader = bokning.Bokningsrads
                    .Where(r =>
                        r.Radtyp == "BOENDE" &&
                        r.Status == "AKTIV" &&
                        r.Boendereservation != null &&
                        r.Boendereservation.Status != "AVBOKAD")
                    .ToList();

                    if (boenderader.Count != 1)
                    {
                        return (
                        false,
                        "Boendeformuläret kräver exakt en aktiv boendereservation. " +
                        "Bokningar utan boende eller med flera boenden kan inte ändras här.");
                    }

                    var rad = boenderader.Single();
                    var reservation = rad.Boendereservation!;

                    if (reservation.IncheckningsDatumTid.HasValue ||
                    reservation.UtcheckningsDatumTid.HasValue)
                    {
                        return (
                        false,
                        "Boendet kan inte ombokas här efter incheckning eller utcheckning.");
                    }

                    // Tillgänglighetskontroll
                    bool upptagen = await context.Boendereservations
                    .AnyAsync(r =>
                        r.BoendeenhetID == boendeenhetId &&
                        r.BoendereservationID != reservation.BoendereservationID &&
                        r.Status != "AVBOKAD" &&
                        r.FranDatumTid < tillDatum &&
                        r.TillDatumTid > frånDatum);

                    if (upptagen)
                    {
                        return (
                        false,
                        "Det valda boendet är redan bokat under vald period av någon annan.");
                    }

                    var enhet = await context.Boendeenhets
                    .Include(b => b.Boendetyp)
                        .ThenInclude(bt => bt.Artikel)
                    .FirstOrDefaultAsync(b =>
                        b.BoendeenhetID == boendeenhetId &&
                        b.Aktiv);

                    if (enhet == null)
                    {
                        return (false, "Boendeenheten hittades inte eller är inaktiv.");
                    }

                    if (!enhet.Boendetyp.Artikel.Aktiv)
                    {
                        return (false, "Boendets artikel är inaktiv.");
                    }

                    if (enhet.Boendetyp.Kapacitet.HasValue &&
                    antalGäster > enhet.Boendetyp.Kapacitet.Value)
                    {
                        return (
                        false,
                        "Antalet gäster överstiger boendets kapacitet.");
                    }

                    var kund = await context.Kunds
                    .Include(k => k.Kundrabatts)
                    .FirstOrDefaultAsync(k =>
                        k.KundID == kundId && k.Aktiv);

                    if (kund == null)
                    {
                        return (false, "Kunden hittades inte eller är inaktiv.");
                    }

                    // Bedöm rabatten vid ombokningen, inte vid ankomstdatumet.
                    decimal rabattProcent = await BeräknaRabattProcentAsync(
                        context, kund, DateTime.UtcNow);

                    if (rabattProcent < 0m || rabattProcent > 100m)
                    {
                        return (
                        false,
                        "Kundens rabatt måste vara mellan 0 och 100 procent.");
                    }

                    int artikelId = enhet.Boendetyp.ArtikelID;

                    var prisregler = await context.Prisregels
                        .Where(p => p.ArtikelID == artikelId && p.Aktiv)
                        .ToListAsync();
                    var prisregel = BoendePrisval.Valj(prisregler, frånDatum);

                    if (prisregel == null)
                    {
                        return (
                        false,
                        "Det saknas en aktiv prisregel för boendet. " +
                        "Ingen ändring har sparats.");
                    }

                    decimal dygnspris = prisregel.Belopp;
                    decimal bruttoBelopp = dygnspris * antalNätter;

                    decimal rabattBelopp = decimal.Round(
                    bruttoBelopp * rabattProcent / 100m,
                    2,
                    MidpointRounding.AwayFromZero);

                    DateTime sparadTid = DateTime.UtcNow;

                    // Uppdatera bokningsdata
                    bokning.Avbestallningsskydd = avbeställningsskydd;
                    bokning.Kommentar = kommentar; // PB-018  Uppdatera kommentar
                    bokning.SenastAndradDatum = sparadTid;

                    rad.ArtikelID = artikelId;
                    rad.PrisregelID = prisregel.PrisregelID;
                    rad.Beskrivning =
                    $"{enhet.Boendetyp.Namn} ({enhet.Enhetskod}) " +
                    $"- {antalNätter} nätter";
                    rad.Antal = antalNätter;
                    rad.Enhetspris = dygnspris;
                    rad.MomsProcent = enhet.Boendetyp.Artikel.MomsProcent;
                    rad.RabattProcent = rabattProcent;
                    rad.RabattBelopp = rabattBelopp;
                    rad.PrisRegistreratDatum = sparadTid;

                    reservation.BoendeenhetID = boendeenhetId;
                    reservation.FranDatumTid = frånDatum;
                    reservation.TillDatumTid = tillDatum;
                    reservation.AntalGaster = antalGäster;

                    // PB-013 Behåll och summera samtliga aktiva tjänster
                    // Radbelopp är databasberäknat och kan vara gammalt före SaveChanges.
                    decimal summaAktivaRader = bokning.Bokningsrads
                    .Where(r => r.Status == "AKTIV")
                    .Sum(r => r.Antal * r.Enhetspris - r.RabattBelopp);

                    // Befintlig lösning har skyddets avgift utanför bokningsraderna.
                    decimal skyddsavgift = avbeställningsskydd ? 300m : 0m;

                    betalningsplan.Totalbelopp =
                    summaAktivaRader + skyddsavgift;

                    context.Entry(bokning)
                    .Property(b => b.SenastAndradDatum)
                    .IsModified = true;

                    await context.SaveChangesAsync();

                    //Generera och spara ombokningsbekräftelse för PB-019

                    await _emailService.SendOmbokningsbekraftelseAsync(
                        bokning.Bokningsnummer,
                        kund.Kundnummer,
                        kund.Epost ?? "saknas@kund.se",
                        enhet.Boendetyp.Namn,
                        enhet.Enhetskod,
                        frånDatum,
                        tillDatum,
                        antalNätter,
                        antalGäster,
                        avbeställningsskydd,
                        kommentar,
                        dygnspris,
                        bruttoBelopp,
                        rabattProcent,
                        rabattBelopp,
                        betalningsplan.Totalbelopp);

                    await transaction.CommitAsync();

                    return (
                    true,
                    $"Bokning {bokning.Bokningsnummer} har ombokats/uppdaterats! " +
                    "Övriga tjänsters datum är oförändrade.");
                });
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Bokningen har ändrats av någon annan. " +
                "Uppdatera bokningsöversikten och öppna bokningen igen.");
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
            when (ex.Number == 1205 || ex.Number == 1222)
        {
            return (
                false,
                "En annan ändring pågår. Uppdatera bokningsöversikten och försök igen.");
        }
        catch (DbUpdateException)
        {
            return (
                false,
                "Bokningen kunde inte uppdateras. " +
                "Kontrollera uppgifterna och uppdatera bokningsöversikten.");
        }
    }

    //  PB-016  Avboka en bokning och frigör resursen 
    //  PB-016  Avboka en bokning och frigör resursen
    public async Task<(bool Lyckades, string Meddelande)> AvbokaBokningAsync(
        int bokningId)
    {
        if (bokningId <= 0)
        {
            return (false, "Välj en giltig bokning.");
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

                    // Alla kontroller och ändringar ingår i samma transaktion.
                    await using var transaction =
                    await context.Database.BeginTransactionAsync(
                        System.Data.IsolationLevel.Serializable);

                    if (!await HarBehorighetAsync(context, Behorighet.HanteraBoendebokningar))
                        return (false, "Du saknar behörighet att ändra eller avboka hela bokningen.");


                    var bokning = await context.Boknings
                    //Inkludera Kund för e-post vid avbokningsbekräftelse PB-019
                    .Include(b => b.Kund)

                    .Include(b => b.Betalningsplan)
                        .ThenInclude(p => p!.Betalningsposts)
                    .Include(b => b.Bokningsrads)
                        .ThenInclude(r => r.Boendereservation)
                    .Include(b => b.Bokningsrads)
                        .ThenInclude(r => r.Uthyrning)
                            .ThenInclude(u => u!.UthyrdUtrustningsenhets)
                    .Include(b => b.Bokningsrads)
                        .ThenInclude(r => r.Skidskoledeltagandes)
                            .ThenInclude(d => d.Skidskoletillfalle)
                    .SingleOrDefaultAsync(b => b.BokningID == bokningId);

                    if (bokning == null)
                    {
                        return (false, "Bokningen hittades inte.");
                    }

                    if (bokning.Bokningsstatus == "AVBOKAD")
                    {
                        return (false, "Bokningen är redan avbokad.");
                    }

                    if (bokning.Bokningsstatus != "UTKAST" &&
                    bokning.Bokningsstatus != "PRELIMINAR" &&
                    bokning.Bokningsstatus != "BEKRAFTAD")
                    {
                        return (
                        false,
                        "Bokningen kan inte avbokas med denna funktion " +
                        "i sin nuvarande status.");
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
                        "Avbokning med betalningshantering stöds inte här ännu.");
                    }

                    if (bokning.Bokningsrads.Any(r =>
                    r.Status != "AKTIV" && r.Status != "AVBOKAD"))
                    {
                        return (
                        false,
                        "Bokningen innehåller poster med en status " +
                        "som inte kan hanteras av avbokningsfunktionen.");
                    }

                    var aktivaRader = bokning.Bokningsrads
                    .Where(r => r.Status == "AKTIV")
                    .ToList();

                    DateTime nu = DateTime.Now;

                    // Kontrollera samtliga tjänster innan någon ändring sparas.
                    foreach (var rad in aktivaRader)
                    {
                        if (rad.Radtyp == "BOENDE")
                        {
                            var reservation = rad.Boendereservation;

                            if (reservation == null)
                            {
                                return (
                                false,
                                "En boendepost saknar reservation. " +
                                "Ingen avbokning har sparats.");
                            }

                            if (reservation.IncheckningsDatumTid.HasValue ||
                            reservation.UtcheckningsDatumTid.HasValue ||
                            reservation.FranDatumTid <= nu)
                            {
                                return (
                                false,
                                "Bokningen innehåller boende som redan har " +
                                "påbörjats eller passerat. Ingen avbokning har sparats.");
                            }
                        }
                        else if (rad.Radtyp == "UTRUSTNING")
                        {
                            var uthyrning = rad.Uthyrning;

                            if (uthyrning == null ||
                            uthyrning.Status != "RESERVERAD" ||
                            uthyrning.UthyrdUtrustningsenhets.Count == 0)
                            {
                                return (
                                false,
                                "En utrustningspost saknar en giltig reserverad uthyrning.");
                            }

                            if (uthyrning.FranDatumTid <= nu ||
                            uthyrning.UthyrdUtrustningsenhets.Any(u =>
                                u.Status != "RESERVERAD" ||
                                u.UtlamnadDatumTid.HasValue ||
                                u.AterlamnadDatumTid.HasValue))
                            {
                                return (
                                false,
                                "Bokningen innehåller en påbörjad uthyrning " +
                                "eller utrustning som inte enbart är reserverad.");
                            }
                        }
                        else if (rad.Radtyp == "SKIDSKOLA")
                        {
                            if (rad.Skidskoledeltagandes.Count == 0)
                            {
                                return (
                                false,
                                "En skidskolepost saknar deltagande. " +
                                "Ingen avbokning har sparats.");
                            }

                            if (rad.Skidskoledeltagandes.Any(d =>
                            d.Status != "BOKAD" ||
                            d.Skidskoletillfalle.StartDatumTid <= nu ||
                            (d.Skidskoletillfalle.Typ != "GRUPP" &&
                             d.Skidskoletillfalle.Typ != "PRIVAT") ||
                            (d.Skidskoletillfalle.Status != "PLANERAD" &&
                             d.Skidskoletillfalle.Status != "FULLBOKAD" &&
                             d.Skidskoletillfalle.Status != "INSTALLD")))
                            {
                                return (
                                false,
                                "Bokningen innehåller skidskoledeltagande " +
                                "som redan påbörjats eller inte är bokningsbart.");
                            }
                        }
                        else
                        {
                            return (
                            false,
                            $"Posttypen {rad.Radtyp} stöds inte av helavbokningen ännu. " +
                            "Ingen avbokning har sparats.");
                        }
                    }

                    var berordaTillfallen = aktivaRader
                    .SelectMany(r => r.Skidskoledeltagandes)
                    .Select(d => d.Skidskoletillfalle)
                    .Distinct()
                    .OrderBy(t => t.SkidskoletillfalleID)
                    .ToList();

                    foreach (var rad in aktivaRader)
                    {
                        rad.Status = "AVBOKAD";

                        if (rad.Boendereservation != null)
                        {
                            rad.Boendereservation.Status = "AVBOKAD";
                        }

                        if (rad.Uthyrning != null)
                        {
                            rad.Uthyrning.Status = "AVBOKAD";

                            // AVBOKAD tillåts inte på UthyrdUtrustningsenhet.
                            // Den överordnade uthyrningens status frigör reservationen.
                            // Ändra inte utrustningsregistrets status heller.
                        }

                        foreach (var deltagande in rad.Skidskoledeltagandes)
                        {
                            deltagande.Status = "AVBOKAD";
                        }
                    }

                    foreach (var tillfalle in berordaTillfallen)
                    {
                        // Uteslut hela den avbokade bokningen eftersom frågan
                        // annars ser de gamla statusvärdena före SaveChanges.
                        int kvarvarandeDeltagare =
                        await context.Skidskoledeltagandes.CountAsync(d =>
                            d.SkidskoletillfalleID ==
                                tillfalle.SkidskoletillfalleID &&
                            d.Bokningsrad.BokningID != bokningId &&
                            d.Status != "AVBOKAD" &&
                            d.Bokningsrad.Status != "AVBOKAD" &&
                            d.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD");

                        if (tillfalle.Status != "INSTALLD")
                        {
                            if (tillfalle.Typ == "PRIVAT" &&
                            kvarvarandeDeltagare == 0)
                            {
                                // En tom privatlektion ska inte blockera läraren
                                // eller räknas som en av dagens fem privatgrupper.
                                tillfalle.Status = "INSTALLD";
                            }
                            else
                            {
                                int kapacitet = tillfalle.Typ == "GRUPP"
                                ? Math.Min(10, (int)tillfalle.MaxDeltagare)
                                : Math.Min(2, (int)tillfalle.MaxDeltagare);

                                tillfalle.Status =
                                kvarvarandeDeltagare >= kapacitet
                                    ? "FULLBOKAD"
                                    : "PLANERAD";
                            }
                        }

                        context.Entry(tillfalle)
                        .Property(t => t.Status)
                        .IsModified = true;
                    }

                    bokning.Bokningsstatus = "AVBOKAD";
                    bokning.SenastAndradDatum = DateTime.UtcNow;

                    // Belopp och bokningsrader behålls som historik.
                    // Ingen återbetalning eller avbokningsavgift beräknas här.
                    betalningsplan.Status = "MAKULERAD";

                    await context.SaveChangesAsync();

                    //Generera och spara avbokningsbekräftelse för PB-019

                    await _emailService.SendAvbokningsbekraftelseAsync(
                        bokning.Bokningsnummer,
                        bokning.Kund?.Kundnummer ?? "Okänt",
                        bokning.Kund?.Epost ?? "saknas@kund.se");

                    await transaction.CommitAsync();

                    return (
                    true,
                    $"Bokning {bokning.Bokningsnummer} är avbokad. " +
                    "Bokningens aktiva tjänster har avbokats och resurser frigjorts. " +
                    "Ingen återbetalning eller avbokningsavgift har beräknats.");
                });
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Bokningen har ändrats av någon annan. " +
                "Uppdatera översikten och försök igen.");
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
            when (ex.Number == 1205 || ex.Number == 1222)
        {
            return (
                false,
                "En annan ändring pågår. " +
                "Uppdatera översikten och försök igen.");
        }
        catch (DbUpdateException)
        {
            return (
                false,
                "Bokningen kunde inte avbokas. " +
                "Uppdatera översikten och kontrollera uppgifterna.");
        }
    }

    // Hämta skapade bokningar för lista

    public async Task<List<BokningLystDTO>> HämtaBokningarAsync()
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        if (!await HarBehorighetAsync(context, Behorighet.LasaBokningar))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet för denna bokningsåtgärd.");
        }

        var bokningar = await context.Boknings
            .Include(b => b.Kund)
                .ThenInclude(k => k.Privatkund)
            .Include(b => b.Kund)
                .ThenInclude(k => k.Foretagskund)
            .Include(b => b.Bokningsrads)
                .ThenInclude(br => br.Boendereservation)
                    .ThenInclude(r => r!.Boendeenhet)
            .Include(b => b.Betalningsplan)
            .AsNoTracking()
            .OrderByDescending(b => b.SkapadDatum)
            .ToListAsync();

        return bokningar.Select(b =>
        {
            var radMedBoende = b.Bokningsrads
                .OrderBy(r => r.BokningsradID)
                .FirstOrDefault(r => r.Boendereservation != null);

            var reservation = radMedBoende?.Boendereservation;

            var förstaRad = b.Bokningsrads
                .OrderBy(r => r.BokningsradID)
                .FirstOrDefault();

            string kundNamn = b.Kund.Kundtyp == "P"
                ? $"{b.Kund.Privatkund?.Fornamn} " +
                  $"{b.Kund.Privatkund?.Efternamn}"
                : b.Kund.Foretagskund?.Foretagsnamn ?? "Kund";

            // PB-021: Läs faktisk incheckningsstatus från databasen.
            string incheckningsstatus = reservation == null
                ? "EJ AKTUELL"
                : reservation.UtcheckningsDatumTid.HasValue
                    ? "UTCHECKAD"
                    : reservation.IncheckningsDatumTid.HasValue
                        ? "INCHECKAD"
                        : "EJ INCHECKAD";

            return new BokningLystDTO
            {
                BokningID = b.BokningID,
                Bokningsnummer = b.Bokningsnummer,

                KundID = b.KundID,
                BoendeenhetID = reservation?.BoendeenhetID ?? 0,

                KundNamn = kundNamn.Trim(),
                BoendeInfo =
                    reservation?.Boendeenhet?.Enhetskod ??
                    förstaRad?.Beskrivning ??
                    "—",

                FranDatum = reservation?.FranDatumTid,
                TillDatum = reservation?.TillDatumTid,
                Totalbelopp = b.Betalningsplan?.Totalbelopp ?? 0m,
                Avbestallningsskydd = b.Avbestallningsskydd,
                Status = b.Bokningsstatus,
                Kommentar = b.Kommentar ?? string.Empty,

                // PB-021
                Incheckningsstatus = incheckningsstatus
            };
        }).ToList();
    }


    #endregion

    #region Rabattberäkning

    // PB-037
    // Privatkundens rabatt beräknas från senaste slutförda bokningen.
    // Företagskund använder aktuell avtalad rabatt.
    private static decimal BeräknaRabattProcent(
        Kund kund,
        DateTime bedomningstidUtc,
        DateTime? senasteSlutfordUtc)
    {
        if (kund.Kundtyp == "P")
        {
            return LogiRabattRegler.BeraknaPrivatkundsrabatt(
                senasteSlutfordUtc,
                bedomningstidUtc);
        }

        DateOnly datum = DateOnly.FromDateTime(bedomningstidUtc);

        return kund.Kundrabatts
            .Where(r =>
                r.Aktiv &&
                r.GiltigFran <= datum &&
                (!r.GiltigTill.HasValue ||
                 r.GiltigTill.Value >= datum))
            .OrderByDescending(r => r.SkapadDatum)
            .Select(r => r.RabattProcent)
            .FirstOrDefault();
    }

    // Kontrollera historiken på nytt när en bokning skapas eller ombokas.
    private static async Task<decimal> BeräknaRabattProcentAsync(
        SkiCenterDbContext context,
        Kund kund,
        DateTime bedomningstidUtc)
    {
        if (kund.Kundtyp == "P")
        {
            return await LogiRabattRegler.HamtaPrivatkundsrabattAsync(
                context,
                kund.KundID,
                bedomningstidUtc);
        }

        return BeräknaRabattProcent(
            kund,
            bedomningstidUtc,
            null);
    }

    #endregion




    #region PB-017 Hämta alla boenden och kontrollera tillgänglighet

    // Hämtar alla aktiva boendeenheter i systemet så att personalen kan välja
    public async Task<List<LedigtBoendeDTO>> HämtaAllaBoendenAsync()
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        if (!await HarBehorighetAsync(context, Behorighet.HanteraBoendebokningar))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet för denna bokningsåtgärd.");
        }

        var enheter = await context.Boendeenhets
            .AsNoTracking()
            .Include(b => b.Boendetyp)
                .ThenInclude(bt => bt.Artikel)
                    .ThenInclude(a => a.Prisregels)
            .Where(b => b.Aktiv)
            .OrderBy(b => b.Enhetskod)
            .ToListAsync();

        return enheter.Select(b =>
        {
            var prisregel = BoendePrisval.Valj(
                b.Boendetyp.Artikel.Prisregels, DateTime.Today);

            return new LedigtBoendeDTO
            {
                BoendeenhetID = b.BoendeenhetID,
                Enhetskod = b.Enhetskod ?? string.Empty,
                BoendetypNamn = b.Boendetyp?.Namn ?? "okänd",
                AntalBaddar = b.Boendetyp?.Kapacitet ?? 0,
                Dygnspris = prisregel?.Belopp ?? 0m,
                ArtikelID = b.Boendetyp?.ArtikelID ?? 0
            };
        }).ToList();
    }

    // Kontrollerar om ett specifikt önskat boende är ledigt eller upptaget för valt datumintervall
    public async Task<(bool ArLedigt, string Enhetskod)> KontrolleraBoendeTillganglighetAsync(
        int boendeenhetId,
        DateTime franDatum,
        DateTime tillDatum)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        if (!await HarBehorighetAsync(context, Behorighet.HanteraBoendebokningar))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet för denna bokningsåtgärd.");
        }

        var enhet = await context.Boendeenhets
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.BoendeenhetID == boendeenhetId);

        if (enhet == null) return (false, "—");

        bool upptagen = await context.Boendereservations
            .AnyAsync(r => r.BoendeenhetID == boendeenhetId &&
                           r.Status != "AVBOKAD" &&
                           r.FranDatumTid < tillDatum &&
                           r.TillDatumTid > franDatum);

        return (!upptagen, enhet.Enhetskod);
    }

    #endregion
}