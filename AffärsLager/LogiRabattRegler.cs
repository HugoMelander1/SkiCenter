using DataLager;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

public static class LogiRabattRegler
{
    // PB-037: 8 % logirabatt från första utcheckningsdagen
    // fram till samma datum 12 månader senare, exklusivt.
    public static async Task<decimal> HamtaPrivatkundsrabattAsync(
        SkiCenterDbContext context,
        int kundId,
        DateTime bedomningstid)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (kundId <= 0)
            throw new ArgumentException("Kundens ID är ogiltigt.");

        bool privatkund = await context.Kunds
            .AsNoTracking()
            .AnyAsync(k =>
                k.KundID == kundId &&
                k.Kundtyp == "P");

        if (!privatkund)
            return 0m;

        // Min ger första utcheckningen. Senare vistelser
        // förlänger därför inte rabattperioden.
        DateTime? forstaUtcheckning =
            await context.Boendereservations
                .AsNoTracking()
                .Where(r =>
                    r.Bokningsrad.Bokning.KundID == kundId &&
                    r.UtcheckningsDatumTid.HasValue &&
                    r.Status != "AVBOKAD" &&
                    r.Bokningsrad.Status != "AVBOKAD" &&
                    r.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD")
                .MinAsync(r => r.UtcheckningsDatumTid);

        return BeraknaPrivatkundsrabatt(
            forstaUtcheckning,
            bedomningstid);
    }

    public static decimal BeraknaPrivatkundsrabatt(
        DateTime? forstaUtcheckning,
        DateTime bedomningstid)
    {
        if (!forstaUtcheckning.HasValue)
            return 0m;

        DateTime start = forstaUtcheckning.Value.Date;
        DateTime slut = start.AddMonths(12);

        // Befintliga anrop skickar UTC.
        // Utcheckningen lagras som lokal tid.
        DateTime idag = (
            bedomningstid.Kind == DateTimeKind.Utc
                ? bedomningstid.ToLocalTime()
                : bedomningstid
            ).Date;

        return idag >= start && idag < slut
            ? 8m
            : 0m;
    }
}