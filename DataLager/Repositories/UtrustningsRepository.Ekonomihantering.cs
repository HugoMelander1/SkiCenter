using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using EntitetsLager.Database;
using Microsoft.EntityFrameworkCore;

namespace DataLager;

public sealed partial class UtrustningsRepository
{
    public async Task<List<UthyrdUtrustningsenhet>> HamtaUtlamningsvalAsync(int enhetId)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        return await db.Set<UthyrdUtrustningsenhet>().AsNoTracking().AsSingleQuery()
            .Include(k => k.Uthyrning).ThenInclude(u => u.Direktbetalningspost)
            .Include(k => k.Uthyrning).ThenInclude(u => u.Bokningsrad)
                .ThenInclude(r => r.Bokning).ThenInclude(b => b.Betalningsplan)
                    .ThenInclude(p => p!.Betalningsposts)
            .Include(k => k.Uthyrning).ThenInclude(u => u.Bokningsrad)
                .ThenInclude(r => r.Bokning).ThenInclude(b => b.Kund).ThenInclude(k => k.Privatkund)
            .Include(k => k.Uthyrning).ThenInclude(u => u.Bokningsrad)
                .ThenInclude(r => r.Bokning).ThenInclude(b => b.Kund).ThenInclude(k => k.Foretagskund)
            .Where(k => k.UtrustningsenhetID == enhetId && k.Status != "AVBOKAD" &&
                k.Uthyrning.Status != "AVBOKAD" && k.Uthyrning.Bokningsrad.Status == "AKTIV" &&
                k.Uthyrning.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD")
            .OrderByDescending(k => k.Uthyrning.FranDatumTid).ToListAsync();
    }

    // Utlämning, ekonomival, betalningspost och historik sparas tillsammans.
    public async Task<string> LamnaUtMedEkonomiAsync(
        int uthyrningId, int enhetId, byte[] uthyrningsversion, byte[] radversion,
        string ekonomihantering, bool betalningBekraftad, bool korkortUppvisat,
        int anvandareId, string? referens, Guid begaranId)
    {
        if (uthyrningId <= 0 || enhetId <= 0 || anvandareId <= 0 || begaranId == Guid.Empty)
            throw new ArgumentException("Välj uthyrning och logga in innan utlämning.");
        if (uthyrningsversion == null || uthyrningsversion.Length == 0 ||
            radversion == null || radversion.Length == 0)
            throw new ArgumentException("Versionsuppgifter saknas. Uppdatera uthyrningarna.");
        if (ekonomihantering != "DIREKTBETALD" && ekonomihantering != "PA_RUMMET")
            throw new ArgumentException("Välj Direktbetald eller På rummet.");
        if (ekonomihantering == "DIREKTBETALD" && !betalningBekraftad)
            throw new ArgumentException("Bekräfta att betalningen har mottagits.");
        referens = string.IsNullOrWhiteSpace(referens) ? null : referens.Trim();
        if (referens?.Length > 100)
            throw new ArgumentException("Betalningsreferensen får vara högst 100 tecken.");
        byte[] forvantadUthyrning = uthyrningsversion.ToArray();
        byte[] forvantadRad = radversion.ToArray();

        await using var strategyDb = await _contextFactory.CreateDbContextAsync();
        var strategy = strategyDb.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var db = await _contextFactory.CreateDbContextAsync();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (!await db.Set<Anvandare>().AnyAsync(a => a.AnvandareID == anvandareId && a.Aktiv))
                throw new InvalidOperationException("En aktiv inloggad användare krävs.");

            var uthyrning = await db.Set<Uthyrning>()
                .Include(u => u.UthyrdUtrustningsenhets).ThenInclude(k => k.Utrustningsenhet)
                    .ThenInclude(e => e.Utrustningstyp)
                .Include(u => u.Direktbetalningspost)
                .Include(u => u.Bokningsrad).ThenInclude(r => r.Bokning)
                    .ThenInclude(b => b.Betalningsplan).ThenInclude(p => p!.Betalningsposts)
                .SingleOrDefaultAsync(u => u.UthyrningID == uthyrningId)
                ?? throw new InvalidOperationException("Uthyrningen finns inte längre.");
            var koppling = uthyrning.UthyrdUtrustningsenhets
                .SingleOrDefault(k => k.UtrustningsenhetID == enhetId)
                ?? throw new InvalidOperationException("Exemplaret hör inte till vald uthyrning.");

            // Ett automatiskt återförsök efter en lyckad commit får inte skapa en ny betalning.
            if (uthyrning.EkonomibegaranID == begaranId &&
                uthyrning.EkonomihanteringAvID == anvandareId &&
                uthyrning.Ekonomihantering == ekonomihantering && koppling.UtlamnadDatumTid.HasValue)
                return "Utlämningen och ekonomihanteringen är redan sparade. Uppdatera listan.";

            var rad = uthyrning.Bokningsrad;
            var bokning = rad.Bokning;
            if (!uthyrning.RowVersion.SequenceEqual(forvantadUthyrning) ||
                !rad.RowVersion.SequenceEqual(forvantadRad))
                throw new InvalidOperationException("Uthyrningen eller priset har ändrats. Uppdatera och välj igen.");
            if (uthyrning.UthyrdUtrustningsenhets.Count != 1)
                throw new InvalidOperationException("Detta utlämningsflöde kräver en uthyrning med exakt ett exemplar.");
            if (rad.Status != "AKTIV" || rad.Radtyp != "UTRUSTNING" ||
                (bokning.Bokningsstatus != "BEKRAFTAD" && bokning.Bokningsstatus != "INCHECKAD"))
                throw new InvalidOperationException("Bokningen måste vara bekräftad eller incheckad och posten aktiv.");
            if (uthyrning.Status != "RESERVERAD" || koppling.Status != "RESERVERAD" ||
                koppling.UtlamnadDatumTid.HasValue || koppling.AterlamnadDatumTid.HasValue ||
                uthyrning.Ekonomihantering != null || uthyrning.DirektbetalningspostID.HasValue)
                throw new InvalidOperationException("Uthyrningen är redan hanterad eller inte reserverad. Uppdatera listan.");
            var enhet = koppling.Utrustningsenhet;
            if (!enhet.Aktiv || !enhet.Utrustningstyp.Aktiv || enhet.Status != "TILLGANGLIG")
                throw new InvalidOperationException("Exemplaret måste vara aktivt och tillgängligt för utlämning.");
            DateTime nu = DateTime.Now;
            if (nu < uthyrning.FranDatumTid || nu >= uthyrning.TillDatumTid)
                throw new InvalidOperationException("Utlämning kan bara göras inom den bokade hyresperioden.");
            bool arSkoter = string.Equals(enhet.Utrustningstyp.Kategori?.Trim(), "SKOTER",
                    StringComparison.OrdinalIgnoreCase) ||
                (enhet.Utrustningstyp.Namn?.Contains("skoter", StringComparison.OrdinalIgnoreCase) ?? false);
            if (arSkoter && !korkortUppvisat)
                throw new InvalidOperationException("Skoterkörkort måste verifieras före utlämning.");
            if (await db.Set<UthyrdUtrustningsenhet>().AnyAsync(k =>
                k.UtrustningsenhetID == enhetId && k.UthyrningID != uthyrningId &&
                k.UtlamnadDatumTid.HasValue && !k.AterlamnadDatumTid.HasValue &&
                (k.Status == "UTLAMNAD" || k.Status == "UTHYRD")))
                throw new InvalidOperationException("Exemplaret är redan utlämnat på en annan uthyrning.");

            var plan = bokning.Betalningsplan;
            if (plan == null || (plan.Status != "AKTIV" && plan.Status != "SLUTFORD"))
                throw new InvalidOperationException("En aktiv eller slutförd betalningsplan krävs.");
            decimal belopp = decimal.Round(rad.Radbelopp ??
                (rad.Antal * rad.Enhetspris - rad.RabattBelopp), 2, MidpointRounding.AwayFromZero);
            if (belopp < 0m || plan.Totalbelopp < belopp)
                throw new InvalidOperationException("Hyrans belopp stämmer inte med betalningsplanen.");

            string betalningsbesked;
            if (ekonomihantering == "PA_RUMMET")
            {
                bool harBoende = await db.Set<Boendereservation>().AnyAsync(b =>
                    b.Bokningsrad.BokningID == bokning.BokningID && b.Bokningsrad.Status == "AKTIV" &&
                    (b.Status == "RESERVERAD" || b.Status == "INCHECKAD") &&
                    !b.UtcheckningsDatumTid.HasValue && b.FranDatumTid <= uthyrning.FranDatumTid &&
                    b.TillDatumTid >= uthyrning.TillDatumTid);
                if (!harBoende)
                    throw new InvalidOperationException("På rummet kräver boende på samma bokning som täcker hyresperioden. " +
                        "Boka utrustningen på kundens boendebokning först.");
                betalningsbesked = "På rummet är sparat. Hyran finns redan i bokningens total; ingen ny betalning registrerades.";
            }
            else
            {
                betalningsbesked = RegistreraDirektbetalning(plan, uthyrning, belopp, anvandareId, referens);
            }

            uthyrning.Ekonomihantering = ekonomihantering;
            uthyrning.EkonomihanteringDatum = DateTime.UtcNow;
            uthyrning.EkonomihanteringAvID = anvandareId;
            uthyrning.EkonomibegaranID = begaranId;
            koppling.Status = "UTLAMNAD";
            koppling.UtlamnadDatumTid = nu;
            enhet.Status = "UTHYRD";
            bokning.SenastAndradDatum = DateTime.UtcNow;
            db.Entry(uthyrning).Property(u => u.RowVersion).OriginalValue = forvantadUthyrning;
            db.Entry(rad).Property(r => r.RowVersion).OriginalValue = forvantadRad;
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return $"Utrustning {enhet.Inventarienummer} har lämnats ut på bokning {bokning.Bokningsnummer}. " + betalningsbesked;
        });
    }

    private static string RegistreraDirektbetalning(Betalningsplan plan, Uthyrning uthyrning,
        decimal belopp, int anvandareId, string? referens)
    {
        if (plan.Betalningsposts.Any(p => p.Belopp < 0m ||
            (p.Status != "BETALD" && p.Status != "VANTAR" && p.Status != "FORSENAD" && p.Status != "MAKULERAD")))
            throw new InvalidOperationException("Betalningsplanen måste kontrolleras i betalningsvyn först.");
        decimal betalt = plan.Betalningsposts.Where(p => p.Status == "BETALD").Sum(p => p.Belopp);
        var obetalda = plan.Betalningsposts.Where(p => p.Status == "VANTAR" || p.Status == "FORSENAD")
            .OrderByDescending(p => p.Forfallodatum).ThenByDescending(p => p.BetalningspostID).ToList();
        decimal obetalt = obetalda.Sum(p => p.Belopp);

        if (betalt >= plan.Totalbelopp)
        {
            if (obetalt > 0m)
                throw new InvalidOperationException("Bokningen är fullbetald men har fortfarande obetalda poster. Rätta planen först.");
            plan.Status = "SLUTFORD";
            return "Bokningen är redan fullbetald. Ingen extra betalning har registrerats.";
        }
        if (belopp <= 0m)
            throw new InvalidOperationException("Kontrollera nollbeloppet i betalningsvyn före direktbetalning.");
        decimal saldo = plan.Totalbelopp - betalt;
        if (saldo < belopp)
            throw new InvalidOperationException("Återstående saldo är mindre än hyran. Kontrollera tidigare betalningar i betalningsvyn först.");
        if (obetalda.Count > 0 && obetalt != saldo)
            throw new InvalidOperationException("Obetalda poster stämmer inte med återstående saldo. Rätta betalningsplanen först.");
        if (obetalda.Count == 0 && saldo != belopp)
            throw new InvalidOperationException("Skapa betalningsposter för bokningens återstående belopp i betalningsvyn först. " +
                "Hela hyran kan då registreras här utan att resten av bokningen saknar betalningsposter.");

        // Flytta hyrans belopp från obetalda poster till en egen betald post.
        // Planens total ändras inte och inga nya förfallodatum för restskulden hittas på.
        decimal attMinska = belopp;
        foreach (var post in obetalda)
        {
            decimal gammalt = post.Belopp;
            decimal minskning = Math.Min(attMinska, gammalt);
            if (minskning == 0m) continue;
            string tidigareStatus = post.Status;
            post.Belopp -= minskning;
            if (post.Belopp == 0m) post.Status = "MAKULERAD";
            post.Betalningsstatushistoriks.Add(new Betalningsstatushistorik
            {
                TidigareStatus = tidigareStatus,
                NyStatus = post.Status,
                AndradDatum = DateTime.UtcNow,
                AndradAvAnvandareID = anvandareId,
                Kommentar = $"PB-028, uthyrning {uthyrning.UthyrningID}: " +
                    $"obetalat belopp {gammalt:N2} → {post.Belopp:N2} kr, överfört till direktbetalning."
            });
            attMinska -= minskning;
        }
        var direktpost = new Betalningspost
        {
            // Återanvänd ett befintligt tillåtet Typ-värde. FK:n identifierar hyrans betalning.
            Typ = "FULLBETALNING",
            Belopp = belopp,
            Forfallodatum = DateOnly.FromDateTime(DateTime.Today),
            Status = "BETALD",
            BetaldDatum = DateTime.UtcNow,
            RegistreradAvID = anvandareId,
            ExternReferens = referens,
            Kommentar = $"PB-028: direktbetalning för uthyrning {uthyrning.UthyrningID}."
        };
        direktpost.Betalningsstatushistoriks.Add(new Betalningsstatushistorik
        {
            NyStatus = "BETALD",
            AndradDatum = DateTime.UtcNow,
            AndradAvAnvandareID = anvandareId,
            Kommentar = $"Betalning mottagen i skidshopen för uthyrning {uthyrning.UthyrningID}."
        });
        plan.Betalningsposts.Add(direktpost);
        uthyrning.Direktbetalningspost = direktpost;
        plan.Status = betalt + belopp >= plan.Totalbelopp ? "SLUTFORD" : "AKTIV";
        return $"Direktbetalning {belopp:N2} kr har registrerats. " +
            $"Kvar på bokningen: {Math.Max(0m, plan.Totalbelopp - betalt - belopp):N2} kr.";
    }
}
