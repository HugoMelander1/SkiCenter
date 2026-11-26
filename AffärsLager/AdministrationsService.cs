using DataLager;
using EntitetsLager.Database;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace AffarsLager;

public sealed class AdministrationsService
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;
    private readonly InloggadAnvandare? _anvandare;

    public AdministrationsService(IDbContextFactory<SkiCenterDbContext> contextFactory,
        InloggadAnvandare? anvandare)
    {
        _contextFactory = contextFactory;
        _anvandare = anvandare;
    }

    private void KravSession()
    {
        if (_anvandare == null || _anvandare.AnvandareID <= 0 ||
            !BehorighetsRegler.HarBehorighet(_anvandare.Roll, Behorighet.HanteraGrunddata))
            throw new UnauthorizedAccessException("Du saknar behörighet att administrera systemet.");
    }

    private async Task<string> KravAdministrationAsync(SkiCenterDbContext context)
    {
        string? roll = await context.Anvandares.AsNoTracking()
            .Where(a => a.AnvandareID == _anvandare!.AnvandareID && a.Aktiv)
            .Select(a => a.Roll.Namn).SingleOrDefaultAsync();
        if (!BehorighetsRegler.HarBehorighet(roll, Behorighet.HanteraGrunddata))
            throw new UnauthorizedAccessException("Din administratörsbehörighet är inte längre giltig.");
        return roll!;
    }

    public async Task<List<AdministrationsPrisDTO>> HamtaPriserAsync()
    {
        KravSession();
        await using var context = await _contextFactory.CreateDbContextAsync();
        await KravAdministrationAsync(context);
        var regler = await context.Prisregels.AsNoTracking().Include(p => p.Artikel)
            .OrderBy(p => p.Artikel.Artikelkod).ThenByDescending(p => p.GiltigFran)
            .ThenByDescending(p => p.PrisregelID).ToListAsync();
        return regler.Select(p => new AdministrationsPrisDTO
        {
            PrisregelID = p.PrisregelID,
            ArtikelID = p.ArtikelID,
            Artikelkod = p.Artikel.Artikelkod,
            Benamning = p.Artikel.Benamning,
            Kategori = p.Artikel.Kategori,
            Belopp = p.Belopp,
            Prisenhet = p.Prisenhet,
            GiltigFran = p.GiltigFran,
            GiltigTill = p.GiltigTill,
            Villkor = string.Join(" | ", new[]
            {
                p.Periodkod,
                p.MinAntal.HasValue || p.MaxAntal.HasValue ? $"Antal {p.MinAntal?.ToString() ?? "–"} till {p.MaxAntal?.ToString() ?? "–"}" : null,
                p.VeckaFran.HasValue || p.VeckaTill.HasValue ? $"Vecka {p.VeckaFran?.ToString() ?? "–"} till {p.VeckaTill?.ToString() ?? "–"}" : null,
                p.VeckodagFran.HasValue || p.VeckodagTill.HasValue ? $"Veckodag {p.VeckodagFran?.ToString() ?? "–"} till {p.VeckodagTill?.ToString() ?? "–"}" : null
            }.Where(v => !string.IsNullOrWhiteSpace(v))),
            Beskrivning = p.Beskrivning,
            Aktiv = p.Aktiv,
            RowVersion = p.RowVersion.ToArray()
        }).ToList();
    }

    public async Task<List<AdministrationsArtikelDTO>> HamtaArtiklarAsync()
    {
        KravSession();
        await using var context = await _contextFactory.CreateDbContextAsync();
        await KravAdministrationAsync(context);
        return await context.Artikels.AsNoTracking().OrderBy(a => a.Artikelkod)
            .Select(a => new AdministrationsArtikelDTO(a.ArtikelID, a.Artikelkod,
                a.Benamning, a.Kategori, a.MomsProcent, a.Aktiv, a.RowVersion)).ToListAsync();
    }

    public async Task<List<AdministrationsRollDTO>> HamtaRollerAsync()
    {
        KravSession();
        await using var context = await _contextFactory.CreateDbContextAsync();
        string roll = await KravAdministrationAsync(context);
        var roller = await context.Rolls.AsNoTracking().OrderBy(r => r.Namn).ToListAsync();
        return roller.Where(r => Administrationsregler.KanSkapaRoll(roll, r.Namn))
            .Select(r => new AdministrationsRollDTO(r.RollID, r.Namn)).ToList();
    }

    public async Task<List<AdministrationsAnvandareDTO>> HamtaAnvandareAsync()
    {
        KravSession();
        await using var context = await _contextFactory.CreateDbContextAsync();
        await KravAdministrationAsync(context);
        return await context.Anvandares.AsNoTracking().OrderBy(a => a.Anvandarnamn)
            .Select(a => new AdministrationsAnvandareDTO(a.AnvandareID, a.Anvandarnamn,
                a.Namn, a.Roll.Namn, a.Aktiv, a.SkapadDatum)).ToListAsync();
    }

    public async Task AndraPrisAsync(int prisregelId, byte[] version, decimal belopp,
        DateTime fran, DateTime? till, string? beskrivning)
    {
        KravSession();
        KravVersion(version);
        var forvantad = version.ToArray();
        await using var strategyContext = await _contextFactory.CreateDbContextAsync();
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var context = await _contextFactory.CreateDbContextAsync();
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            await KravAdministrationAsync(context);
            var tidigare = await context.Prisregels.Include(p => p.Artikel)
                .SingleOrDefaultAsync(p => p.PrisregelID == prisregelId)
                ?? throw new InvalidOperationException("Priset finns inte längre. Uppdatera listan.");
            if (!tidigare.RowVersion.SequenceEqual(forvantad))
                throw new DbUpdateConcurrencyException("Priset har ändrats. Uppdatera och välj det igen.");
            if (!tidigare.Artikel.Aktiv)
                throw new InvalidOperationException("Aktivera artikeln innan du ändrar dess pris.");
            var nytt = Administrationsregler.SkapaPrisversion(tidigare, belopp,
                DateOnly.FromDateTime(fran), till.HasValue ? DateOnly.FromDateTime(till.Value) : null,
                beskrivning, DateOnly.FromDateTime(DateTime.Today));
            var andra = await context.Prisregels.Where(p => p.ArtikelID == tidigare.ArtikelID &&
                p.PrisregelID != prisregelId && p.Aktiv).ToListAsync();
            if (andra.Any(p => Administrationsregler.PrisreglerOverlappar(p, nytt)))
                throw new InvalidOperationException("Det finns redan ett pris med överlappande datum och villkor. Välj den senaste prisversionen eller andra datum.");
            string gamla = PrisSnapshot(tidigare);
            Administrationsregler.AvslutaTidigarePris(tidigare, nytt.GiltigFran);
            context.Entry(tidigare).Property(p => p.RowVersion).OriginalValue = forvantad;
            context.Prisregels.Add(nytt);
            await context.SaveChangesAsync();
            Audit(context, "Prisregel", tidigare.PrisregelID, "UPDATE", gamla, PrisSnapshot(tidigare), "Tidigare prisversion avslutad.");
            Audit(context, "Prisregel", nytt.PrisregelID, "INSERT", null, PrisSnapshot(nytt), "Ny prisversion. Sparade bokningspriser har inte ändrats.");
            await context.SaveChangesAsync();
            await transaction.CommitAsync();
        });
    }

    public async Task SparaArtikelAsync(int artikelId, byte[] version,
        string benamning, decimal moms, bool aktiv)
    {
        KravSession();
        KravVersion(version);
        benamning = (benamning ?? "").Trim();
        if (benamning.Length < 1 || benamning.Length > 100)
            throw new ArgumentException("Benämningen ska innehålla 1–100 tecken.");
        if (moms < 0m || moms > 100m || decimal.Round(moms, 2) != moms)
            throw new ArgumentException("Moms ska vara mellan 0 och 100 procent med högst två decimaler.");
        var forvantad = version.ToArray();
        await using var strategyContext = await _contextFactory.CreateDbContextAsync();
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var context = await _contextFactory.CreateDbContextAsync();
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            await KravAdministrationAsync(context);
            var artikel = await context.Artikels.SingleOrDefaultAsync(a => a.ArtikelID == artikelId)
                ?? throw new InvalidOperationException("Artikeln hittades inte.");
            if (!artikel.RowVersion.SequenceEqual(forvantad))
                throw new DbUpdateConcurrencyException("Artikeln har ändrats. Uppdatera och välj den igen.");
            string gamla = JsonSerializer.Serialize(new { artikel.Benamning, artikel.MomsProcent, artikel.Aktiv });
            artikel.Benamning = benamning;
            artikel.MomsProcent = moms;
            artikel.Aktiv = aktiv;
            context.Entry(artikel).Property(a => a.RowVersion).OriginalValue = forvantad;
            Audit(context, "Artikel", artikelId, "UPDATE", gamla,
                JsonSerializer.Serialize(new { artikel.Benamning, artikel.MomsProcent, artikel.Aktiv }), "Artikelns grunduppgifter ändrade.");
            await context.SaveChangesAsync();
            await transaction.CommitAsync();
        });
    }

    public async Task SkapaAnvandareAsync(string anvandarnamn, string namn,
        int rollId, string losenord)
    {
        KravSession();
        anvandarnamn = (anvandarnamn ?? "").Trim();
        namn = string.IsNullOrWhiteSpace(namn) ? anvandarnamn : namn.Trim();
        if (anvandarnamn.Length < 1 || anvandarnamn.Length > 100 ||
            anvandarnamn.Any(c => !char.IsLetterOrDigit(c) && c != '.' && c != '_' && c != '-'))
            throw new ArgumentException("Användarnamnet får innehålla 1–100 bokstäver, siffror, punkt, bindestreck eller understreck.");
        if (namn.Length > 150)
            throw new ArgumentException("Namnet får vara högst 150 tecken.");
        if (string.IsNullOrWhiteSpace(losenord) || losenord.Length < 3 || losenord.Length > 128)
            throw new ArgumentException("Lösenordet ska innehålla 3–128 tecken.");
        if (rollId <= 0) throw new ArgumentException("Välj en roll.");
        await using var strategyContext = await _contextFactory.CreateDbContextAsync();
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                await using var context = await _contextFactory.CreateDbContextAsync();
                await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                string skaparroll = await KravAdministrationAsync(context);
                var roll = await context.Rolls.AsNoTracking().SingleOrDefaultAsync(r => r.RollID == rollId)
                    ?? throw new InvalidOperationException("Rollen finns inte längre.");
                if (!Administrationsregler.KanSkapaRoll(skaparroll, roll.Namn))
                    throw new UnauthorizedAccessException("Du får inte skapa konton med den rollen. Endast Master får skapa Master-konton.");
                if (await context.Anvandares.AnyAsync(a => a.Anvandarnamn == anvandarnamn))
                    throw new InvalidOperationException("Användarnamnet används redan. Välj ett annat.");
                var anvandare = new Anvandare
                {
                    Anvandarnamn = anvandarnamn,
                    Namn = namn,
                    RollID = rollId,
                    Aktiv = true,
                    SkapadDatum = DateTime.UtcNow
                };
                anvandare.LosenordHash = new PasswordHasher<Anvandare>().HashPassword(anvandare, losenord);
                context.Anvandares.Add(anvandare);
                await context.SaveChangesAsync();
                Audit(context, "Anvandare", anvandare.AnvandareID, "INSERT", null,
                    JsonSerializer.Serialize(new { anvandare.Anvandarnamn, anvandare.Namn, Roll = roll.Namn, anvandare.Aktiv }), "Nytt användarkonto skapat.");
                await context.SaveChangesAsync();
                await transaction.CommitAsync();
            });
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627))
        {
            throw new InvalidOperationException("Användarnamnet används redan. Uppdatera listan och välj ett annat.");
        }
    }

    private static void KravVersion(byte[]? version)
    {
        if (version == null || version.Length == 0)
            throw new ArgumentException("Uppdatera listan och välj posten igen.");
    }

    private static string PrisSnapshot(Prisregel p) => JsonSerializer.Serialize(new
    {
        p.ArtikelID,
        p.Belopp,
        p.GiltigFran,
        p.GiltigTill,
        p.Aktiv,
        p.Prisenhet,
        p.Periodkod,
        p.MinAntal,
        p.MaxAntal,
        p.VeckaFran,
        p.VeckaTill,
        p.VeckodagFran,
        p.VeckodagTill,
        p.Beskrivning
    });

    private void Audit(SkiCenterDbContext context, string tabell, int id,
        string atgard, string? gamla, string? nya, string kommentar) =>
        context.Auditloggs.Add(new Auditlogg
        {
            AnvandareID = _anvandare!.AnvandareID,
            HandelseDatum = DateTime.UtcNow,
            Tabellnamn = tabell,
            PostID = id.ToString(),
            Atgard = atgard,
            GamlaVarden = gamla,
            NyaVarden = nya,
            Kommentar = kommentar
        });
}
