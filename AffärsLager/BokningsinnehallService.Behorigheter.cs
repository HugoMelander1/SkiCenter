using DataLager;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

public sealed partial class BokningsinnehallService
{
    private async Task KravUnderlagsbehorighetAsync(
        SkiCenterDbContext context,
        Behorighet behorighet,
        int? anvandareId = null)
    {
        if (_inloggadAnvandare == null ||
            _inloggadAnvandare.AnvandareID <= 0 ||
            (anvandareId.HasValue &&
             anvandareId.Value != _inloggadAnvandare.AnvandareID))
        {
            throw new UnauthorizedAccessException(
                "En giltig inloggad användare krävs.");
        }

        string? roll = await context.Anvandares.AsNoTracking()
            .Where(a => a.AnvandareID == _inloggadAnvandare.AnvandareID && a.Aktiv)
            .Select(a => a.Roll.Namn)
            .SingleOrDefaultAsync();

        if (!BehorighetsRegler.HarBehorighet(roll, behorighet))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet för denna åtgärd.");
        }
    }

    public async Task KontrolleraFakturaexportAsync(int underlagId)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravUnderlagsbehorighetAsync(
            context, Behorighet.ExporteraFaktureringsunderlag);

        var underlag = await context.Faktureringsunderlags.AsNoTracking()
            .Where(u => u.FaktureringsunderlagID == underlagId)
            .Select(u => new { u.Status })
            .SingleOrDefaultAsync();

        if (underlag == null || underlag.Status == "MAKULERAT")
        {
            throw new InvalidOperationException(
                "Underlaget saknas eller är makulerat och kan inte exporteras.");
        }
    }
}
