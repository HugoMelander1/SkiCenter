using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using EntitetsLager.Database;
using Microsoft.EntityFrameworkCore;

namespace DataLager;

public sealed class BetalningsRepository
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;
    public BetalningsRepository(IDbContextFactory<SkiCenterDbContext> contextFactory)
        => _contextFactory = contextFactory;

    public async Task<List<Betalningsplan>> HamtaBetalningsplanerAsync()
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        return await db.Set<Betalningsplan>().AsNoTracking()
            .Include(p => p.Bokning).ThenInclude(b => b.Kund).ThenInclude(k => k.Privatkund)
            .Include(p => p.Bokning).ThenInclude(b => b.Kund).ThenInclude(k => k.Foretagskund)
            .Include(p => p.Betalningsposts)
            .OrderByDescending(p => p.SkapadDatum).ToListAsync();
    }

    // För befintliga planer som helt saknar betalningsposter.
    // Förfallodatum anges uttryckligen av personalen enligt bokningens villkor.
    public async Task SkapaFullbetalningspostAsync(int bokningId, DateOnly forfallodatum, int anvandareId)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await KontrolleraAnvandareAsync(db, anvandareId);
        var plan = await db.Set<Betalningsplan>().Include(p => p.Bokning)
            .Include(p => p.Betalningsposts).SingleOrDefaultAsync(p => p.BokningID == bokningId);
        if (plan is null) throw new InvalidOperationException("Bokningen saknar betalningsplan.");
        if (plan.Status != "AKTIV" || plan.Bokning.Bokningsstatus == "AVBOKAD")
            throw new InvalidOperationException("Betalningsplanen är inte aktiv eller bokningen är avbokad.");
        if (plan.Betalningsposts.Any())
            throw new InvalidOperationException("Betalningsposter finns redan. Uppdatera listan.");
        if (plan.Totalbelopp <= 0)
            throw new InvalidOperationException("Beloppet måste vara större än noll.");
        var post = new Betalningspost
        {
            Typ = "FULLBETALNING",
            Belopp = plan.Totalbelopp,
            Forfallodatum = forfallodatum,
            Status = "VANTAR",
            RegistreradAvID = anvandareId,
            Kommentar = "Fullbetalningspost skapad manuellt enligt bokningens betalningsvillkor."
        };
        post.Betalningsstatushistoriks.Add(new Betalningsstatushistorik
        {
            NyStatus = "VANTAR",
            AndradDatum = DateTime.UtcNow,
            AndradAvAnvandareID = anvandareId,
            Kommentar = "Betalningspost skapad manuellt."
        });
        plan.Betalningsposts.Add(post);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task MarkeraSomBetaldAsync(int betalningspostId, int anvandareId,
        string? externReferens, string? kommentar)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await KontrolleraAnvandareAsync(db, anvandareId);
        var post = await db.Set<Betalningspost>().Include(p => p.Betalningsplan)
            .ThenInclude(p => p.Betalningsposts)
            .SingleOrDefaultAsync(p => p.BetalningspostID == betalningspostId);
        if (post is null) throw new InvalidOperationException("Betalningsposten hittades inte.");
        if (post.Betalningsplan.Status != "AKTIV")
            throw new InvalidOperationException("Betalningsplanen är inte aktiv. Uppdatera listan.");
        if (post.Status == "BETALD") throw new InvalidOperationException("Posten är redan betald.");
        if (post.Status != "VANTAR" && post.Status != "FORSENAD")
            throw new InvalidOperationException("Posten kan inte registreras som betald.");
        string tidigare = post.Status;
        DateTime nu = DateTime.UtcNow;
        post.Status = "BETALD";
        post.BetaldDatum = nu;
        post.RegistreradAvID = anvandareId;
        if (!string.IsNullOrWhiteSpace(externReferens)) post.ExternReferens = externReferens.Trim();
        if (!string.IsNullOrWhiteSpace(kommentar)) post.Kommentar = kommentar.Trim();
        post.Betalningsstatushistoriks.Add(new Betalningsstatushistorik
        {
            TidigareStatus = tidigare,
            NyStatus = "BETALD",
            AndradDatum = nu,
            AndradAvAnvandareID = anvandareId,
            Kommentar = string.IsNullOrWhiteSpace(kommentar)
                ? "Betalning registrerad manuellt." : kommentar.Trim()
        });
        var plan = post.Betalningsplan;
        decimal betalt = plan.Betalningsposts.Where(p => p.Status == "BETALD").Sum(p => p.Belopp);
        bool obetalda = plan.Betalningsposts.Any(p => p.Status != "BETALD" && p.Status != "MAKULERAD");
        plan.Status = !obetalda && betalt >= plan.Totalbelopp ? "SLUTFORD" : "AKTIV";
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    // Rättar en felaktig betalningsregistrering. Ingen faktisk återbetalning sker.
    public async Task AngraBetalningsregistreringAsync(
        int betalningspostId,
        int anvandareId,
        string motivering)
    {
        if (string.IsNullOrWhiteSpace(motivering) || motivering.Trim().Length > 250)
            throw new ArgumentException("Ange en motivering på högst 250 tecken.");

        await using var db = await _contextFactory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await KontrolleraAnvandareAsync(db, anvandareId);

        var post = await db.Set<Betalningspost>()
            .Include(p => p.Betalningsplan)
                .ThenInclude(plan => plan.Bokning)
            .SingleOrDefaultAsync(p => p.BetalningspostID == betalningspostId);

        if (post is null)
            throw new InvalidOperationException("Betalningsposten hittades inte.");

        var plan = post.Betalningsplan;
        if ((plan.Status != "AKTIV" && plan.Status != "SLUTFORD") ||
            plan.Bokning.Bokningsstatus == "AVBOKAD")
            throw new InvalidOperationException(
                "Betalningen kan inte rättas i bokningens eller betalningsplanens nuvarande status.");

        if (post.Status != "BETALD")
            throw new InvalidOperationException(
                "Endast en betald post kan rättas. Uppdatera betalningslistan.");

        DateTime nu = DateTime.UtcNow;
        DateOnly idag = DateOnly.FromDateTime(DateTime.Today);
        string nyStatus = post.Forfallodatum < idag ? "FORSENAD" : "VANTAR";

        // Spara rättelsen i historiken innan fälten ändras.
        // Den ursprungliga BETALD-händelsen tas inte bort.
        db.Set<Betalningsstatushistorik>().Add(new Betalningsstatushistorik
        {
            BetalningspostID = post.BetalningspostID,
            TidigareStatus = "BETALD",
            NyStatus = nyStatus,
            AndradDatum = nu,
            AndradAvAnvandareID = anvandareId,
            Kommentar = motivering.Trim()
        });

        post.Status = nyStatus;
        post.BetaldDatum = null;
        post.RegistreradAvID = anvandareId;
        // ExternReferens och tidigare kommentar behålls för spårbarhet.
        plan.Status = "AKTIV";

        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static async Task KontrolleraAnvandareAsync(SkiCenterDbContext db, int id)
    {
        if (id <= 0 || !await db.Set<Anvandare>().AnyAsync(a => a.AnvandareID == id && a.Aktiv))
            throw new InvalidOperationException("En aktiv inloggad användare krävs.");
    }
}
