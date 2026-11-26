using DataLager;
using EntitetsLager.Database;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AffarsLager;

public sealed class InloggningsService
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;
    private readonly PasswordHasher<Anvandare> _passwordHasher = new();

    public InloggningsService(
        IDbContextFactory<SkiCenterDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<InloggadAnvandare?> LoggaInAsync(
        string anvandarnamn,
        string losenord)
    {
        if (string.IsNullOrWhiteSpace(anvandarnamn) ||
            string.IsNullOrWhiteSpace(losenord))
        {
            return null;
        }

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        var anvandare = await context.Anvandares
            .Include(a => a.Roll)
            .SingleOrDefaultAsync(
                a => a.Anvandarnamn == anvandarnamn.Trim());

        if (anvandare is null ||
            !anvandare.Aktiv ||
            anvandare.Roll is null)
        {
            return null;
        }

        var resultat = _passwordHasher.VerifyHashedPassword(
            anvandare,
            anvandare.LosenordHash,
            losenord);

        if (resultat == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (resultat == PasswordVerificationResult.SuccessRehashNeeded)
        {
            anvandare.LosenordHash =
                _passwordHasher.HashPassword(
                    anvandare,
                    losenord);

            await context.SaveChangesAsync();
        }

        return new InloggadAnvandare
        {
            AnvandareID = anvandare.AnvandareID,
            Anvandarnamn = anvandare.Anvandarnamn,
            Namn = anvandare.Namn,
            Roll = anvandare.Roll.Namn
        };
    }

}