using DataLager;
using EntitetsLager.Database;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

#region DTO

public record BekraftelseDTO
{
    public int BekraftelseID { get; init; }
    public string Bokningsnummer { get; init; } = string.Empty;
    public string KundEpost { get; init; } = string.Empty;
    public string Amne { get; init; } = string.Empty;
    public string Meddelande { get; init; } = string.Empty;
    public DateTime SkickatDatum { get; init; }
    public string Typ { get; init; } = string.Empty;
}

#endregion

public class EmailService
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;

    private readonly InloggadAnvandare? _inloggadAnvandare;

    public EmailService(
        IDbContextFactory<SkiCenterDbContext> contextFactory,
        InloggadAnvandare? anvandare = null)
    {
        _contextFactory = contextFactory;
        _inloggadAnvandare = anvandare;
    }

    private async Task<bool> HarBekraftelsebehorighetAsync(
        SkiCenterDbContext context)
    {
        if (_inloggadAnvandare == null ||
            _inloggadAnvandare.AnvandareID <= 0)
        {
            return false;
        }

        string? roll = await context.Anvandares.AsNoTracking()
            .Where(a =>
                a.AnvandareID == _inloggadAnvandare.AnvandareID &&
                a.Aktiv)
            .Select(a => a.Roll.Namn)
            .SingleOrDefaultAsync();

        return BehorighetsRegler.HarBehorighet(
            roll, Behorighet.HanteraBekraftelser);
    }

    //Skapar en ny bekräftelse-post och sparar den i databasen.
    public async Task SparaBekraftelseAsync(string bokningsnummer, string kundEpost, string amne, string meddelande, string typ)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        if (!await HarBekraftelsebehorighetAsync(context))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet att hantera bekräftelser.");
        }

        var bekraftelse = new Bekraftelse
        {
            Bokningsnummer = bokningsnummer,
            KundEpost = kundEpost,
            Amne = amne,
            Meddelande = meddelande,
            SkickatDatum = DateTime.UtcNow,
            Typ = typ
        };

        context.Bekraftelse.Add(bekraftelse);
        await context.SaveChangesAsync();
    }

    // Genererar och sparar en bokningsbekräftelse
    public async Task SendBokningsbekraftelseAsync(
        string bokningsnummer,
        string kundnummer,
        string kundEpost,
        string boendetypNamn,
        string enhetskod,
        DateTime franDatum,
        DateTime tillDatum,
        int antalNatter,
        int antalGaster,
        bool avbestallningsskydd,
        string? kommentar,
        decimal dygnspris,
        decimal bruttoBelopp,
        decimal rabattProcent,
        decimal rabattBelopp,
        decimal totalbelopp)
    {
        string epostText = $@"BOKNINGSBEKRÄFTELSE – SKICENTER
        --------------------------------------------------
        Bokningsnummer: {bokningsnummer}
        Kundnummer: {kundnummer}
        E-post: {kundEpost}

        BOKADE ARTIKLAR & TJÄNSTER:
          • Boende: {boendetypNamn} ({enhetskod})
          • Period: {franDatum:yyyy-MM-dd} till {tillDatum:yyyy-MM-dd} ({antalNatter} nätter)
          • Antal gäster: {antalGaster}
          • Tillval: {(avbestallningsskydd ? "Avbeställningsskydd inkluderat (300 kr)" : "Inga tillval")}
            {(string.IsNullOrWhiteSpace(kommentar) ? "" : $"• Kommentar: {kommentar}")}

        BETALNINGSINFORMATION:
          • Dygnspris: {dygnspris:N0} kr x {antalNatter} nätter = {bruttoBelopp:N0} kr
          • Rabatt ({rabattProcent}%): -{rabattBelopp:N0} kr
          • Totalbelopp att betala: {totalbelopp:N0} kr

        BOKNINGS- OCH AVBOKNINGSREGLER:
          1. Avbokning med avbeställningsskydd kan ske fram till dagen före ankomst med full återbetalning (exkl. skyddets kostnad).
          2. Avbokning utan avbeställningsskydd ger 50% återbetalning om den sker minst 21 dagar före ankomst. Därefter utgår ingen återbetalning.
          3. Incheckning sker från kl. 15:00 och utcheckning senast kl. 11:00.

        Varmt välkommen till SkiCenter!";

        await SparaBekraftelseAsync(
            bokningsnummer,
            string.IsNullOrWhiteSpace(kundEpost) ? "saknas@kund.se" : kundEpost,
            $"Bokningsbekräftelse {bokningsnummer}",
            epostText,
            "Bokning");
    }

    /// Genererar och sparar en ombokningsbekräftelse
    public async Task SendOmbokningsbekraftelseAsync(
        string bokningsnummer,
        string kundnummer,
        string kundEpost,
        string boendetypNamn,
        string enhetskod,
        DateTime franDatum,
        DateTime tillDatum,
        int antalNatter,
        int antalGaster,
        bool avbestallningsskydd,
        string? kommentar,
        decimal dygnspris,
        decimal bruttoBelopp,
        decimal rabattProcent,
        decimal rabattBelopp,
        decimal totalbelopp)
    {
        string epostText = $@"OMBOKNINGSBEKRÄFTELSE – SKICENTER
        --------------------------------------------------
        Bokningsnummer: {bokningsnummer}
        Kundnummer: {kundnummer}
        E-post: {kundEpost}

        UPPDATERADE ARTIKLAR & TJÄNSTER:
          • Boende: {boendetypNamn} ({enhetskod})
          • Ny Period: {franDatum:yyyy-MM-dd} till {tillDatum:yyyy-MM-dd} ({antalNatter} nätter)
          • Antal gäster: {antalGaster}
          • Tillval: {(avbestallningsskydd ? "Avbeställningsskydd inkluderat (300 kr)" : "Inga tillval")}
            {(string.IsNullOrWhiteSpace(kommentar) ? "" : $"• Kommentar: {kommentar}")}

        BETALNINGSINFORMATION:
          • Dygnspris: {dygnspris:N0} kr x {antalNatter} nätter = {bruttoBelopp:N0} kr
          • Rabatt ({rabattProcent}%): -{rabattBelopp:N0} kr
          • Nytt Totalbelopp: {totalbelopp:N0} kr

        BOKNINGS- OCH AVBOKNINGSREGLER:
          1. Avbokning med avbeställningsskydd kan ske fram till dagen före ankomst med full återbetalning (exkl. skyddets kostnad).
          2. Avbokning utan avbeställningsskydd ger 50% återbetalning om den sker minst 21 dagar före ankomst. Därefter utgår ingen återbetalning.
          3. Incheckning sker från kl. 15:00 och utcheckning senast kl. 11:00.

        Vänliga hälsningar,
        SkiCenter";

        await SparaBekraftelseAsync(
            bokningsnummer,
            string.IsNullOrWhiteSpace(kundEpost) ? "saknas@kund.se" : kundEpost,
            $"Ombokningsbekräftelse {bokningsnummer}",
            epostText,
            "Ombokning");
    }

    /// Genererar och sparar en avbokningsbekräftelse.
    public async Task SendAvbokningsbekraftelseAsync(
        string bokningsnummer,
        string kundnummer,
        string kundEpost)
    {
        string epostText = $@"AVBOKNINGSBEKRÄFTELSE – SKICENTER
        --------------------------------------------------
        Bokningsnummer: {bokningsnummer}
        Kundnummer: {kundnummer}
        E-post: {kundEpost}

        STATUS:
        Din bokning har avbokats.

        AVBOKNINGSVILLKOR:
          • Vid giltigt avbeställningsskydd återbetalas beloppet i enlighet med gällande regler.
          • Har du frågor om återbetalning eller din faktura, vänligen kontakta vår kundtjänst.

        Med vänlig hälsning,
        SkiCenter";

        await SparaBekraftelseAsync(
            bokningsnummer,
            string.IsNullOrWhiteSpace(kundEpost) ? "saknas@kund.se" : kundEpost,
            $"Avbokningsbekräftelse {bokningsnummer}",
            epostText,
            "Avbokning");
    }

    /// Hämtar alla sparade bekräftelser sorterade med de nyaste först.
    public async Task<List<BekraftelseDTO>> HämtaAllaBekraftelserAsync()
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        if (!await HarBekraftelsebehorighetAsync(context))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet att hantera bekräftelser.");
        }

        var lista = await context.Bekraftelse
            .AsNoTracking()
            .OrderByDescending(b => b.SkickatDatum)
            .ToListAsync();

        return lista.Select(b => new BekraftelseDTO
        {
            BekraftelseID = b.BekraftelseID,
            Bokningsnummer = b.Bokningsnummer,
            KundEpost = b.KundEpost,
            Amne = b.Amne,
            Meddelande = b.Meddelande,
            SkickatDatum = b.SkickatDatum,
            Typ = b.Typ
        }).ToList();
    }




    // en metod som skickar om en bekräftelse genom att hämta den senaste sparade bekräftelsen 
    public async Task<(bool Lyckades, string Meddelande)> SkickaOmBekraftelseAsync(string bokningsnummer)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        if (!await HarBekraftelsebehorighetAsync(context))
        {
            return (false, "Du saknar behörighet att hantera bekräftelser.");
        }

        // Hämtar den senaste sparade bekräftelsen för bokningen
        var senastBekraftelse = await context.Bekraftelse
            .AsNoTracking()
            .Where(b => b.Bokningsnummer == bokningsnummer)
            .OrderByDescending(b => b.SkickatDatum)
            .FirstOrDefaultAsync();

        if (senastBekraftelse == null)
        {
            return (false, $"Ingen tidigare bekräftelse hittades för bokning {bokningsnummer}.");
        }

        // Sparar en ny kopia med nuvarande tidstämpel
        await SparaBekraftelseAsync(
            senastBekraftelse.Bokningsnummer,
            senastBekraftelse.KundEpost,
            $"{senastBekraftelse.Amne} (Kopia)",
            senastBekraftelse.Meddelande,
            senastBekraftelse.Typ);

        return (true, $"Ny bekräftelse har skickats för bokning {bokningsnummer}!");
    }

}