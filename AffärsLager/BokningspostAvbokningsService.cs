using DataLager;
using EntitetsLager.Database;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

public sealed class BokningspostAvbokningsService
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;
    private readonly InloggadAnvandare? _inloggadAnvandare;

    public BokningspostAvbokningsService(
        IDbContextFactory<SkiCenterDbContext> contextFactory,
        InloggadAnvandare? anvandare = null)
    {
        _contextFactory = contextFactory;
        _inloggadAnvandare = anvandare;
    }

    private async Task<bool> FarAvbokaPostAsync(
        SkiCenterDbContext context,
        string radtyp)
    {
        if (_inloggadAnvandare == null ||
            _inloggadAnvandare.AnvandareID <= 0)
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

        bool kanHanteraBoendebokningar =
            BehorighetsRegler.HarBehorighet(
                roll,
                Behorighet.HanteraBoendebokningar);

        return radtyp switch
        {
            "BOENDE" => kanHanteraBoendebokningar,

            "UTRUSTNING" =>
                kanHanteraBoendebokningar ||
                BehorighetsRegler.HarBehorighet(
                    roll,
                    Behorighet.HanteraUtrustning),

            "SKIDSKOLA" =>
                kanHanteraBoendebokningar ||
                BehorighetsRegler.HarBehorighet(
                    roll,
                    Behorighet.HanteraSkidskola),

            _ => false
        };
    }

    public async Task<(bool Lyckades, string Meddelande)> AvbokaPostAsync(
        int bokningId,
        int bokningsradId,
        byte[] rowVersion)
    {
        if (bokningId <= 0 || bokningsradId <= 0)
        {
            return (false, "Välj en bokning och en bokningspost.");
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

                    var rad = await context.Bokningsrads
                        .Include(r => r.Bokning)
                            .ThenInclude(b => b.Betalningsplan)
                                .ThenInclude(p => p!.Betalningsposts)
                        .Include(r => r.Boendereservation)
                        .Include(r => r.Uthyrning)
                            .ThenInclude(u => u!.UthyrdUtrustningsenhets)
                        .Include(r => r.Skidskoledeltagandes)
                            .ThenInclude(d => d.Skidskoletillfalle)
                        .SingleOrDefaultAsync(r =>
                            r.BokningsradID == bokningsradId &&
                            r.BokningID == bokningId);

                    if (rad == null)
                    {
                        return (
                            false,
                            "Posten hittades inte under den valda bokningen.");
                    }

                    if (!await FarAvbokaPostAsync(context, rad.Radtyp))
                    {
                        return (
                            false,
                            "Du saknar behörighet att avboka denna posttyp.");
                    }

                    if (!rad.RowVersion.SequenceEqual(forvantadVersion))
                    {
                        return (
                            false,
                            "Posten har ändrats. Uppdatera listan och välj den igen.");
                    }

                    if (rad.Status != "AKTIV")
                    {
                        return (false, "Posten är inte aktiv.");
                    }

                    var bokning = rad.Bokning;

                    if (bokning.Bokningsstatus != "UTKAST" &&
                        bokning.Bokningsstatus != "PRELIMINAR" &&
                        bokning.Bokningsstatus != "BEKRAFTAD" &&
                        bokning.Bokningsstatus != "INCHECKAD")
                    {
                        return (
                            false,
                            "Posten kan inte avbokas i bokningens nuvarande status.");
                    }

                    var betalningsplan = bokning.Betalningsplan;

                    if (betalningsplan == null ||
                        (betalningsplan.Status != "AKTIV" &&
                         betalningsplan.Status != "SLUTFORD"))
                    {
                        return (
                            false,
                            "Bokningen måste ha en aktiv betalningsplan.");
                    }

                    if (betalningsplan.Betalningsposts.Any(p =>
                        p.Belopp < 0m ||
                        (p.Status != "BETALD" && p.Status != "VANTAR" &&
                         p.Status != "FORSENAD" && p.Status != "MAKULERAD")))
                    {
                        return (
                            false,
                            "Betalningsplanen innehåller poster som måste hanteras manuellt.");
                    }

                    if (rad.Radtyp != "UTRUSTNING" &&
                        rad.Radtyp != "SKIDSKOLA" &&
                        rad.Radtyp != "BOENDE")
                    {
                        return (
                            false,
                            "Denna posttyp stöds inte för delavbokning.");
                    }

                    var ovrigaAktivaRader = context.Bokningsrads
                        .Where(r =>
                            r.BokningID == bokningId &&
                            r.BokningsradID != bokningsradId &&
                            r.Status == "AKTIV");

                    if (!await ovrigaAktivaRader.AnyAsync())
                    {
                        return (
                            false,
                            "Detta är bokningens sista aktiva post. " +
                            "Använd Avboka hela bokningen i stället.");
                    }

                    DateTime nu = DateTime.Now;
                    bool tomPrivatlektion = false;

                    if (rad.Radtyp == "UTRUSTNING")
                    {
                        var uthyrning = rad.Uthyrning;

                        if (uthyrning == null ||
                            uthyrning.Status != "RESERVERAD" ||
                            uthyrning.UthyrdUtrustningsenhets.Count == 0)
                        {
                            return (
                                false,
                                "Posten saknar en giltig reserverad uthyrning.");
                        }

                        if (uthyrning.FranDatumTid <= nu)
                        {
                            return (
                                false,
                                "Hyresperioden har redan börjat. " +
                                "Den kan inte avbokas med denna funktion.");
                        }

                        if (uthyrning.UthyrdUtrustningsenhets.Any(u =>
                            u.Status != "RESERVERAD" ||
                            u.UtlamnadDatumTid.HasValue ||
                            u.AterlamnadDatumTid.HasValue))
                        {
                            return (
                                false,
                                "Utrustningen är inte enbart reserverad. " +
                                "Utlämnad eller återlämnad utrustning kan inte avbokas här.");
                        }

                        uthyrning.Status = "AVBOKAD";

                        // Ändra inte utrustningsregistrets status.
                        // Tillgängligheten frigörs genom den överordnade
                        // uthyrningens status.
                        // Exemplarens status lämnas oförändrad eftersom
                        // AVBOKAD inte tillåts där.
                    }
                    else if (rad.Radtyp == "SKIDSKOLA")
                    {
                        var deltaganden =
                            rad.Skidskoledeltagandes.ToList();

                        if (deltaganden.Count == 0)
                        {
                            return (
                                false,
                                "Posten saknar registrerat skidskoledeltagande.");
                        }

                        if (deltaganden.Any(d =>
                            d.Status != "BOKAD" ||
                            (d.Skidskoletillfalle.Typ != "GRUPP" &&
                             d.Skidskoletillfalle.Typ != "PRIVAT") ||
                            (d.Skidskoletillfalle.Status != "PLANERAD" &&
                             d.Skidskoletillfalle.Status != "FULLBOKAD") ||
                            d.Skidskoletillfalle.StartDatumTid <= nu))
                        {
                            return (
                                false,
                                "Endast bokade deltagare på framtida, öppna " +
                                "grupp- eller privatlektioner kan avbokas här.");
                        }

                        foreach (var deltagande in deltaganden)
                        {
                            deltagande.Status = "AVBOKAD";
                        }

                        var tillfallen = deltaganden
                            .Select(d => d.Skidskoletillfalle)
                            .Distinct()
                            .OrderBy(t => t.SkidskoletillfalleID)
                            .ToList();

                        foreach (var tillfalle in tillfallen)
                        {
                            // Den avbokade raden utesluts uttryckligen.
                            // Databasfrågan ser annars dess gamla status
                            // före sparning.
                            int kvarvarandeDeltagare =
                                await context.Skidskoledeltagandes.CountAsync(d =>
                                    d.SkidskoletillfalleID ==
                                        tillfalle.SkidskoletillfalleID &&
                                    d.BokningsradID != bokningsradId &&
                                    d.Status != "AVBOKAD" &&
                                    d.Bokningsrad.Status != "AVBOKAD" &&
                                    d.Bokningsrad.Bokning.Bokningsstatus !=
                                        "AVBOKAD");

                            if (tillfalle.Typ == "PRIVAT" &&
                                kvarvarandeDeltagare == 0)
                            {
                                // En tom privatlektion ska inte blockera
                                // läraren eller räknas som en av dagens
                                // fem privatgrupper.
                                tillfalle.Status = "INSTALLD";
                                tomPrivatlektion = true;
                            }
                            else
                            {
                                int kapacitet = tillfalle.Typ == "PRIVAT"
                                    ? Math.Min(2, (int)tillfalle.MaxDeltagare)
                                    : Math.Min(10, (int)tillfalle.MaxDeltagare);

                                tillfalle.Status =
                                    kvarvarandeDeltagare >= kapacitet
                                        ? "FULLBOKAD"
                                        : "PLANERAD";
                            }

                            // Versionen ska följa även en deltagaravbokning.
                            context.Entry(tillfalle)
                                .Property(t => t.Status)
                                .IsModified = true;
                        }
                    }
                    else
                    {
                        var reservation = rad.Boendereservation;

                        if (reservation == null ||
                            reservation.Status != "RESERVERAD" ||
                            reservation.FranDatumTid <= nu ||
                            reservation.IncheckningsDatumTid.HasValue ||
                            reservation.UtcheckningsDatumTid.HasValue)
                        {
                            return (
                                false,
                                "Endast en framtida, inte incheckad " +
                                "boendereservation kan delavbokas här.");
                        }

                        reservation.Status = "AVBOKAD";
                    }

                    decimal kvarvarandeBelopp =
                        await ovrigaAktivaRader.SumAsync(r =>
                            (decimal?)(r.Radbelopp ??
                                (r.Antal * r.Enhetspris - r.RabattBelopp)))
                        ?? 0m;

                    // Befintlig struktur lagrar skyddets 300 kr
                    // utanför raderna.
                    decimal skyddsavgift =
                        bokning.Avbestallningsskydd ? 300m : 0m;

                    decimal nyttTotalbelopp =
                        kvarvarandeBelopp + skyddsavgift;

                    if (kvarvarandeBelopp < 0m || nyttTotalbelopp < 0m)
                    {
                        return (
                            false,
                            "Bokningen innehåller ogiltiga belopp. " +
                            "Ingen avbokning sparades.");
                    }

                    decimal registreratBetalt =
                        betalningsplan.Betalningsposts
                            .Where(p => p.Status == "BETALD")
                            .Sum(p => p.Belopp);

                    var obetalda = betalningsplan.Betalningsposts
                        .Where(p =>
                            p.Status == "VANTAR" ||
                            p.Status == "FORSENAD")
                        .OrderByDescending(p => p.Forfallodatum)
                        .ThenByDescending(p => p.BetalningspostID)
                        .ToList();

                    decimal kvarAttBetala =
                        Math.Max(0m, nyttTotalbelopp - registreratBetalt);

                    decimal obetaltFore =
                        obetalda.Sum(p => p.Belopp);

                    bool harGiltigaPoster =
                        betalningsplan.Betalningsposts
                            .Any(p => p.Status != "MAKULERAD");

                    // Skapa inga nya betalningsvillkor eller förfallodatum här.
                    // Utan poster uppdateras endast totalen, precis som tidigare.
                    if (harGiltigaPoster && obetaltFore < kvarAttBetala)
                    {
                        return (
                            false,
                            "Betalningsposterna täcker inte den nya totalsumman. " +
                            "Betalningsplanen måste rättas innan posten kan avbokas.");
                    }

                    decimal minskning =
                        Math.Max(0m, obetaltFore - kvarAttBetala);

                    foreach (var betalpost in obetalda)
                    {
                        decimal tidigareBelopp = betalpost.Belopp;
                        decimal minskaMed =
                            Math.Min(minskning, tidigareBelopp);

                        decimal nyttBelopp =
                            tidigareBelopp - minskaMed;

                        if (minskaMed == 0m && tidigareBelopp != 0m)
                        {
                            continue;
                        }

                        string tidigareStatus = betalpost.Status;

                        betalpost.Belopp = nyttBelopp;

                        if (nyttBelopp == 0m)
                        {
                            betalpost.Status = "MAKULERAD";
                        }

                        betalpost.Betalningsstatushistoriks.Add(
                            new Betalningsstatushistorik
                            {
                                TidigareStatus = tidigareStatus,
                                NyStatus = betalpost.Status,
                                AndradDatum = DateTime.UtcNow,
                                Kommentar =
                                    $"Delavbokning av rad {bokningsradId}. " +
                                    $"Belopp ändrat från {tidigareBelopp:N2} " +
                                    $"till {nyttBelopp:N2} kr."
                            });

                        minskning -= minskaMed;
                    }

                    betalningsplan.Status =
                        kvarAttBetala == 0m ? "SLUTFORD" : "AKTIV";

                    rad.Status = "AVBOKAD";

                    context.Entry(rad)
                        .Property(r => r.RowVersion)
                        .OriginalValue = forvantadVersion;

                    betalningsplan.Totalbelopp = nyttTotalbelopp;

                    bokning.SenastAndradDatum = DateTime.UtcNow;

                    context.Entry(bokning)
                        .Property(b => b.SenastAndradDatum)
                        .IsModified = true;

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    string meddelande =
                        $"Posten har avbokats på bokning {bokning.Bokningsnummer}. " +
                        $"Nytt totalbelopp: {betalningsplan.Totalbelopp:N2} kr.";

                    decimal overskott =
                        Math.Max(0m, registreratBetalt - nyttTotalbelopp);

                    if (overskott > 0m)
                    {
                        meddelande +=
                            $" Registrerat betalt överstiger totalen med {overskott:N2} kr. " +
                            "Hantera överskottet manuellt. " +
                            "Ingen återbetalning har genomförts.";
                    }

                    if (tomPrivatlektion)
                    {
                        meddelande +=
                            " Privatlektionen är nu inställd eftersom inga " +
                            "deltagare återstår. Lärarens pass har frigjorts.";
                    }

                    return (true, meddelande);
                });
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Bokningen eller posten har ändrats. " +
                "Uppdatera översikten och försök igen.");
        }
        catch (SqlException ex)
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
                "Posten kunde inte avbokas. " +
                "Uppdatera översikten och kontrollera uppgifterna.");
        }
    }
}