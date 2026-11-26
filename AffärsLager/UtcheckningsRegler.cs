using EntitetsLager.Database;
using System;
using System.Linq;

namespace AffarsLager;

public static class UtcheckningsRegler
{
    // PB-053: Kontrollera både betalningsplanen och dess betalningsposter.
    public static (bool Lyckades, string Meddelande)
        KontrolleraBetalning(Betalningsplan? plan)
    {
        if (plan == null ||
            (plan.Status != "AKTIV" && plan.Status != "SLUTFORD") ||
            plan.Totalbelopp < 0m ||
            plan.Betalningsposts.Any(p => p.Belopp < 0m))
        {
            return (
                false,
                "Kontrollera bokningens betalningsplan före utcheckning.");
        }

        decimal betalt = plan.Betalningsposts
            .Where(p => p.Status == "BETALD")
            .Sum(p => p.Belopp);

        decimal kvarAttBetala =
            Math.Max(0m, plan.Totalbelopp - betalt);

        if (kvarAttBetala > 0m)
        {
            return (
                false,
                $"Utcheckning stoppad: {kvarAttBetala:N2} kr återstår att betala. " +
                "Hantera beloppet och registrera betalningen först.");
        }

        if (plan.Betalningsposts.Any(p =>
            p.Status != "BETALD" &&
            p.Status != "MAKULERAD"))
        {
            return (
                false,
                "Utcheckning stoppad: obetalda eller oklara betalningsposter finns. " +
                "Hantera posterna och registrera betalningen först.");
        }

        return (true, string.Empty);
    }
}