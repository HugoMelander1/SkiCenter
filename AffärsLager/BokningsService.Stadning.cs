using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

public partial class BokningsService
{
    public async Task<(bool Lyckades, string Meddelande)> MarkeraStadatAsync(
        int reservationId)
    {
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

                    // Context finns nu och kan användas i kontrollen.
                    if (!await HarBehorighetAsync(
                        context,
                        Behorighet.HanteraReception))
                    {
                        return (
                            false,
                            "Du saknar behörighet att hantera reception och städning.");
                    }

                    var reservation = await context.Boendereservations
                        .SingleOrDefaultAsync(r =>
                            r.BoendereservationID == reservationId);

                    if (reservation == null ||
                        !reservation.UtcheckningsDatumTid.HasValue)
                    {
                        return (
                            false,
                            "Välj ett faktiskt utcheckat rum.");
                    }

                    if (reservation.StadadDatumTid.HasValue)
                    {
                        return (
                            false,
                            "Rummet är redan markerat som städat. Uppdatera listan.");
                    }

                    // En äldre utcheckning får inte godkänna en senare städning.
                    var senasteId = await context.Boendereservations
                        .Where(r =>
                            r.BoendeenhetID == reservation.BoendeenhetID &&
                            r.UtcheckningsDatumTid.HasValue)
                        .OrderByDescending(r => r.UtcheckningsDatumTid)
                        .ThenByDescending(r => r.BoendereservationID)
                        .Select(r => r.BoendereservationID)
                        .FirstAsync();

                    if (senasteId != reservationId)
                    {
                        return (
                            false,
                            "En nyare utcheckning finns för rummet. Uppdatera listan.");
                    }

                    bool upptaget = await context.Boendereservations
                        .AnyAsync(r =>
                            r.BoendeenhetID == reservation.BoendeenhetID &&
                            r.IncheckningsDatumTid.HasValue &&
                            !r.UtcheckningsDatumTid.HasValue &&
                            r.Status != "AVBOKAD");

                    if (upptaget)
                    {
                        return (
                            false,
                            "Rummet har en incheckad gäst och kan inte " +
                            "godkännas för städning här.");
                    }

                    reservation.StadadDatumTid = DateTime.Now;

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return (
                        true,
                        "Rummet är markerat som städat och kan checkas in igen.");
                });
        }
        catch (DbUpdateConcurrencyException)
        {
            return (
                false,
                "Rummet har ändrats. Uppdatera listan och försök igen.");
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
                "Städningen kunde inte sparas. Uppdatera listan och försök igen.");
        }
    }
}