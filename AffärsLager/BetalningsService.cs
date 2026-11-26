using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DataLager;
using Microsoft.EntityFrameworkCore;

namespace AffarsLager;

public sealed record BetalningsRadDTO
{
    public int BokningID { get; init; }
    public int BetalningsplanID { get; init; }
    public int? BetalningspostID { get; init; }
    public string Bokningsnummer { get; init; } = string.Empty;
    public string KundNamn { get; init; } = string.Empty;
    public string Typ { get; init; } = string.Empty;
    public decimal? Belopp { get; init; }
    public DateOnly? Forfallodatum { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTime? BetaldDatum { get; init; }
    public string? ExternReferens { get; init; }
    public decimal BokningensTotalbelopp { get; init; }
    public decimal RegistreratBetalt { get; init; }
    public decimal KvarAttBetala { get; init; }
    public bool ArForfallen { get; init; }
    public bool KanMarkerasBetald { get; init; }
    public bool KanSkapaBetalningspost { get; init; }
    public bool KanAngraBetalning { get; init; }
}

public sealed class BetalningsService
{
    private readonly BetalningsRepository _repository;
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;
    private readonly InloggadAnvandare? _inloggadAnvandare;

    public BetalningsService(
        BetalningsRepository repository,
        IDbContextFactory<SkiCenterDbContext> contextFactory,
        InloggadAnvandare? anvandare)
    {
        _repository = repository;
        _contextFactory = contextFactory;
        _inloggadAnvandare = anvandare;
    }

    private async Task KontrolleraBehorighetAsync(
        Behorighet behorighet,
        int? anvandareId = null)
    {
        if (_inloggadAnvandare == null ||
            _inloggadAnvandare.AnvandareID <= 0 ||
            (anvandareId.HasValue &&
             anvandareId.Value != _inloggadAnvandare.AnvandareID))
        {
            throw new InvalidOperationException(
                "En giltig inloggad användare krävs.");
        }

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        string? roll = await context.Anvandares
            .AsNoTracking()
            .Where(a =>
                a.AnvandareID == _inloggadAnvandare.AnvandareID &&
                a.Aktiv)
            .Select(a => a.Roll.Namn)
            .SingleOrDefaultAsync();

        if (!BehorighetsRegler.HarBehorighet(roll, behorighet))
        {
            throw new InvalidOperationException(
                "Du saknar behörighet för betalningsåtgärden.");
        }
    }

    public async Task<List<BetalningsRadDTO>> HamtaBetalningarAsync()
    {
        await KontrolleraBehorighetAsync(
            Behorighet.LasaBokningar);

        var planer =
            await _repository.HamtaBetalningsplanerAsync();

        var resultat = new List<BetalningsRadDTO>();
        var idag = DateOnly.FromDateTime(DateTime.Today);

        foreach (var plan in planer)
        {
            var kund = plan.Bokning.Kund;

            string namn = kund.Kundtyp == "P"
                ? $"{kund.Privatkund?.Fornamn} {kund.Privatkund?.Efternamn}".Trim()
                : kund.Foretagskund?.Foretagsnamn ?? "Företag";

            decimal betalt = plan.Betalningsposts
                .Where(p => p.Status == "BETALD")
                .Sum(p => p.Belopp);

            bool aktiv =
                plan.Status == "AKTIV" &&
                plan.Bokning.Bokningsstatus != "AVBOKAD";

            var grund = new BetalningsRadDTO
            {
                BokningID = plan.BokningID,
                BetalningsplanID = plan.BetalningsplanID,
                Bokningsnummer = plan.Bokning.Bokningsnummer,
                KundNamn = namn,
                BokningensTotalbelopp = plan.Totalbelopp,
                RegistreratBetalt = betalt,
                KvarAttBetala = Math.Max(
                    0m,
                    plan.Totalbelopp - betalt)
            };

            if (!plan.Betalningsposts.Any())
            {
                resultat.Add(grund with
                {
                    Typ = "—",

                    Status = plan.Status == "MAKULERAD"
                        ? "MAKULERAD"
                        : "BETALNINGSPOSTER SAKNAS",

                    KanSkapaBetalningspost =
                        aktiv && plan.Totalbelopp > 0
                });

                continue;
            }

            foreach (var post in plan.Betalningsposts)
            {
                bool obetald =
                    post.Status == "VANTAR" ||
                    post.Status == "FORSENAD";

                bool forfallen =
                    aktiv &&
                    obetald &&
                    post.Forfallodatum < idag;

                resultat.Add(grund with
                {
                    BetalningspostID = post.BetalningspostID,
                    Typ = post.Typ,
                    Belopp = post.Belopp,
                    Forfallodatum = post.Forfallodatum,

                    Status = plan.Status == "MAKULERAD"
                        ? "MAKULERAD"
                        : forfallen
                            ? "FORSENAD"
                            : post.Status,

                    BetaldDatum = post.BetaldDatum,
                    ExternReferens = post.ExternReferens,
                    ArForfallen = forfallen,
                    KanMarkerasBetald = aktiv && obetald,

                    KanAngraBetalning =
                        post.Status == "BETALD" &&
                        (plan.Status == "AKTIV" ||
                         plan.Status == "SLUTFORD") &&
                        plan.Bokning.Bokningsstatus != "AVBOKAD"
                });
            }
        }

        return resultat
            .OrderByDescending(p => p.ArForfallen)
            .ThenBy(p => p.Forfallodatum ?? DateOnly.MaxValue)
            .ToList();
    }

    public async Task MarkeraSomBetaldAsync(
        int postId,
        int anvandareId,
        string? referens,
        string? kommentar)
    {
        if (postId <= 0 || anvandareId <= 0)
        {
            throw new ArgumentException(
                "Välj en post och logga in.");
        }

        await KontrolleraBehorighetAsync(
            Behorighet.RegistreraBetalningar,
            anvandareId);

        await _repository.MarkeraSomBetaldAsync(
            postId,
            anvandareId,
            referens,
            kommentar);
    }

    public async Task AngraBetalningsregistreringAsync(
        int postId,
        int anvandareId,
        string motivering)
    {
        if (postId <= 0 || anvandareId <= 0)
        {
            throw new ArgumentException(
                "Välj en betalningspost och logga in.");
        }

        if (string.IsNullOrWhiteSpace(motivering) ||
            motivering.Trim().Length > 250)
        {
            throw new ArgumentException(
                "Ange en motivering på högst 250 tecken.");
        }

        await KontrolleraBehorighetAsync(
            Behorighet.RegistreraBetalningar,
            anvandareId);

        await _repository.AngraBetalningsregistreringAsync(
            postId,
            anvandareId,
            motivering.Trim());
    }

    public async Task SkapaFullbetalningspostAsync(
        int bokningId,
        DateOnly datum,
        int anvandareId)
    {
        if (bokningId <= 0 || anvandareId <= 0)
        {
            throw new ArgumentException(
                "Välj en bokning och logga in.");
        }

        await KontrolleraBehorighetAsync(
            Behorighet.RegistreraBetalningar,
            anvandareId);

        await _repository.SkapaFullbetalningspostAsync(
            bokningId,
            datum,
            anvandareId);
    }
}