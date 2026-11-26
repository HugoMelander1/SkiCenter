using AffärsLager.DTO;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

public partial class BokningsService
{
    // PB-021: Registrera faktisk incheckning av boendegäst.
    public async Task<(bool Lyckades, string Meddelande)> CheckaInAsync(
        int bokningId)
    {
        if (bokningId <= 0)
            return (false, "Välj en giltig bokning.");

        await using var strategyContext =
            await _contextFactory.CreateDbContextAsync();

        var strategy =
            strategyContext.Database.CreateExecutionStrategy();

        try
        {
            return await strategy.ExecuteAsync<
                (bool Lyckades, string Meddelande)>(async () =>
                {
                    await using var context =
                        await _contextFactory.CreateDbContextAsync();

                    await using var transaction =
                        await context.Database.BeginTransactionAsync(
                            System.Data.IsolationLevel.Serializable);

                    // Kontrollera behörighet efter att context skapats.
                    if (!await HarBehorighetAsync(
                        context,
                        Behorighet.HanteraReception))
                    {
                        return (
                            false,
                            "Du saknar behörighet att hantera reception och städning.");
                    }

                    var bokning = await context.Boknings
                        .Include(b => b.Bokningsrads)
                            .ThenInclude(r => r.Boendereservation)
                        .FirstOrDefaultAsync(b =>
                            b.BokningID == bokningId);

                    if (bokning == null)
                        return (false, "Bokningen hittades inte.");

                    if (bokning.Bokningsstatus != "BEKRAFTAD")
                    {
                        return (
                            false,
                            "Endast bekräftade bokningar kan checkas in.");
                    }

                    var reservationer = bokning.Bokningsrads
                        .Where(r =>
                            r.Radtyp == "BOENDE" &&
                            r.Status == "AKTIV" &&
                            r.Boendereservation != null &&
                            r.Boendereservation.Status != "AVBOKAD")
                        .Select(r => r.Boendereservation!)
                        .ToList();

                    if (reservationer.Count != 1)
                    {
                        return (
                            false,
                            "Incheckning kräver exakt en aktiv boendereservation.");
                    }

                    var reservation = reservationer.Single();

                    if (reservation.IncheckningsDatumTid.HasValue)
                        return (false, "Gästen är redan incheckad.");

                    if (reservation.UtcheckningsDatumTid.HasValue)
                        return (false, "Gästen är redan utcheckad.");

                    if (reservation.Status != "RESERVERAD")
                    {
                        return (
                            false,
                            "Boendereservationen har inte status RESERVERAD.");
                    }

                    DateTime nu = DateTime.Now;

                    // PB-022: Kontrollera städningen efter senaste avresan.
                    var senasteAvresa = await context.Boendereservations
                        .Where(r =>
                            r.BoendeenhetID == reservation.BoendeenhetID &&
                            r.UtcheckningsDatumTid.HasValue)
                        .OrderByDescending(r => r.UtcheckningsDatumTid)
                        .ThenByDescending(r => r.BoendereservationID)
                        .FirstOrDefaultAsync();

                    if (senasteAvresa != null &&
                        !senasteAvresa.StadadDatumTid.HasValue)
                    {
                        return (
                            false,
                            "Incheckning stoppad: rummet måste markeras som städat först.");
                    }

                    if (nu.Date < reservation.FranDatumTid.Date)
                    {
                        return (
                            false,
                            "Det är för tidigt att checka in gästen.");
                    }

                    if (nu.Date >= reservation.TillDatumTid.Date)
                    {
                        return (
                            false,
                            "Bokningens avresedatum har redan uppnåtts.");
                    }

                    reservation.IncheckningsDatumTid = nu;
                    reservation.Status = "INCHECKAD";

                    bokning.SenastAndradDatum = DateTime.UtcNow;

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return (
                        true,
                        $"Gästen på bokning {bokning.Bokningsnummer} " +
                        "har checkats in.");
                });
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Bokningen har ändrats av någon annan. " +
                "Uppdatera listan och försök igen.");
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
            when (ex.Number == 1205 || ex.Number == 1222)
        {
            return (
                false,
                "En annan ändring pågår. Försök igen.");
        }
        catch (DbUpdateException)
        {
            return (
                false,
                "Incheckningen kunde inte sparas i databasen.");
        }
    }

    // PB-053: Kontrollera betalningar och registrera faktisk utcheckning.
    public async Task<(bool Lyckades, string Meddelande)> CheckaUtAsync(
        int bokningId)
    {
        if (bokningId <= 0)
            return (false, "Välj en giltig bokning.");

        await using var strategyContext =
            await _contextFactory.CreateDbContextAsync();

        var strategy =
            strategyContext.Database.CreateExecutionStrategy();

        try
        {
            return await strategy.ExecuteAsync<
                (bool Lyckades, string Meddelande)>(async () =>
                {
                    await using var context =
                        await _contextFactory.CreateDbContextAsync();

                    await using var transaction =
                        await context.Database.BeginTransactionAsync(
                            System.Data.IsolationLevel.Serializable);

                    if (!await HarBehorighetAsync(
                        context,
                        Behorighet.HanteraReception))
                    {
                        return (
                            false,
                            "Du saknar behörighet att hantera reception och städning.");
                    }

                    var bokning = await context.Boknings
                        .Include(b => b.Bokningsrads)
                            .ThenInclude(r => r.Boendereservation)
                        .Include(b => b.Betalningsplan)
                            .ThenInclude(p => p!.Betalningsposts)
                        .SingleOrDefaultAsync(b =>
                            b.BokningID == bokningId);

                    if (bokning == null)
                        return (false, "Bokningen hittades inte.");

                    if (bokning.Bokningsstatus != "BEKRAFTAD" &&
                        bokning.Bokningsstatus != "INCHECKAD")
                    {
                        return (
                            false,
                            "Bokningen kan inte checkas ut i sin nuvarande status.");
                    }

                    var reservationer = bokning.Bokningsrads
                        .Where(r =>
                            r.Radtyp == "BOENDE" &&
                            r.Status == "AKTIV" &&
                            r.Boendereservation != null &&
                            r.Boendereservation.Status != "AVBOKAD")
                        .Select(r => r.Boendereservation!)
                        .ToList();

                    if (reservationer.Count != 1)
                    {
                        return (
                            false,
                            "Utcheckning kräver exakt en aktiv boendereservation.");
                    }

                    var reservation = reservationer.Single();

                    if (reservation.UtcheckningsDatumTid.HasValue)
                        return (false, "Gästen är redan utcheckad.");

                    if (!reservation.IncheckningsDatumTid.HasValue ||
                        reservation.Status != "INCHECKAD")
                    {
                        return (
                            false,
                            "Gästen måste vara incheckad innan utcheckning.");
                    }

                    var betalningskontroll =
                        UtcheckningsRegler.KontrolleraBetalning(
                            bokning.Betalningsplan);

                    if (!betalningskontroll.Lyckades)
                        return betalningskontroll;

                    reservation.UtcheckningsDatumTid = DateTime.Now;
                    reservation.StadadDatumTid = null;
                    reservation.Status = "UTCHECKAD";

                    // Andra tjänster i samlingsbokningen kan fortsätta.
                    bokning.SenastAndradDatum = DateTime.UtcNow;

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return (
                        true,
                        "Gästen är utcheckad. Faktisk utcheckningstid har sparats.");
                });
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Bokningen har ändrats. Uppdatera listan och försök igen.");
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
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
                "Utcheckningen kunde inte sparas. " +
                "Kontrollera databasens statusregler och försök igen.");
        }
    }

    // PB-022: Visa rum vars senaste utcheckning saknar godkänd städning.
    public async Task<List<UtcheckatRumDTO>> HamtaUtcheckadeRumAsync()
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        if (!await HarBehorighetAsync(
            context,
            Behorighet.HanteraReception))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet att läsa städlistan.");
        }

        return await context.Boendereservations
            .AsNoTracking()
            .Where(r =>
                r.UtcheckningsDatumTid.HasValue &&
                !r.StadadDatumTid.HasValue &&
                !context.Boendereservations.Any(n =>
                    n.BoendeenhetID == r.BoendeenhetID &&
                    n.UtcheckningsDatumTid.HasValue &&
                    (
                        n.UtcheckningsDatumTid > r.UtcheckningsDatumTid ||
                        (
                            n.UtcheckningsDatumTid == r.UtcheckningsDatumTid &&
                            n.BoendereservationID > r.BoendereservationID
                        )
                    )))
            .OrderByDescending(r => r.UtcheckningsDatumTid)
            .ThenBy(r => r.Boendeenhet.Enhetskod)
            .Select(r => new UtcheckatRumDTO(
                r.BoendereservationID,
                r.Boendeenhet.Enhetskod,
                r.UtcheckningsDatumTid!.Value))
            .ToListAsync();
    }
}