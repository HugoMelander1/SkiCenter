using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EntitetsLager.Database;
using Microsoft.EntityFrameworkCore;

namespace DataLager;

public sealed partial class UtrustningsRepository
{
    // Alla aktiva kunder kan hittas, även utan utlämnad utrustning.
    // Inaktiva kunder med saker kvar ute måste också kunna hanteras.
    public async Task<List<Kund>> SokKunderForAterlamningAsync(string? soktext)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        var kundIds = db.Set<UthyrdUtrustningsenhet>()
            .Where(k => (k.Status == "UTLAMNAD" || k.Status == "UTHYRD") &&
                !k.AterlamnadDatumTid.HasValue)
            .Select(k => k.Uthyrning.Bokningsrad.Bokning.KundID);
        var query = db.Set<Kund>().AsNoTracking()
            .Include(k => k.Privatkund).Include(k => k.Foretagskund)
            .Where(k => k.Aktiv || kundIds.Contains(k.KundID));
        if (!string.IsNullOrWhiteSpace(soktext))
        {
            string text = soktext.Trim().ToLower();
            query = query.Where(k => k.Kundnummer.ToLower().Contains(text) ||
                (k.Privatkund != null &&
                    ((k.Privatkund.Fornamn + " " + k.Privatkund.Efternamn).ToLower().Contains(text))) ||
                (k.Foretagskund != null && k.Foretagskund.Foretagsnamn.ToLower().Contains(text)));
        }
        return await query.OrderBy(k => k.Kundnummer).ToListAsync();
    }

    // Bokningstabellen visar alla kundens bokningar, oberoende av utrustningsstatus.
    public async Task<List<Bokning>> HamtaKundensBokningarForAterlamningAsync(int kundId)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        return await db.Set<Bokning>().AsNoTracking()
            .Include(b => b.Betalningsplan)
            .Where(b => b.KundID == kundId)
            .OrderByDescending(b => b.SkapadDatum).ThenByDescending(b => b.BokningID)
            .ToListAsync();
    }

    public async Task<List<UthyrdUtrustningsenhet>> HamtaKundensUtelamnadeAsync(int kundId)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        return await db.Set<UthyrdUtrustningsenhet>().AsNoTracking()
            .Include(k => k.Utrustningsenhet).ThenInclude(e => e.Utrustningstyp)
            .Include(k => k.Uthyrning).ThenInclude(u => u.Bokningsrad).ThenInclude(r => r.Bokning)
            .Where(k => k.Uthyrning.Bokningsrad.Bokning.KundID == kundId &&
                (k.Status == "UTLAMNAD" || k.Status == "UTHYRD") && !k.AterlamnadDatumTid.HasValue)
            .OrderBy(k => k.Uthyrning.TillDatumTid).ThenBy(k => k.Utrustningsenhet.Inventarienummer)
            .ToListAsync();
    }
}
