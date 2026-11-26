using DataLager;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

public partial class BokningsService
{
    private readonly InloggadAnvandare? _inloggadAnvandare;

    private async Task<bool> HarBehorighetAsync(
        SkiCenterDbContext context,
        Behorighet behorighet)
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

        return BehorighetsRegler.HarBehorighet(
            roll,
            behorighet);
    }
}