using EntitetsLager.Database;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AffarsLager;

public static class BoendePrisval
{
    // Giltighetsdatum avser ankomst. Priset kopieras till bokningsraden vid sparning.
    public static Prisregel? Valj(IEnumerable<Prisregel> regler, DateTime ankomst)
    {
        DateOnly datum = DateOnly.FromDateTime(ankomst);
        return regler.Where(p => p.Aktiv && p.GiltigFran <= datum &&
                (!p.GiltigTill.HasValue || p.GiltigTill.Value >= datum))
            .OrderByDescending(p => p.GiltigFran)
            .ThenBy(p => p.PrisregelID)
            .FirstOrDefault();
    }
}
