using DataLager;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EntitetsLager.Database;
using AffärsLager.DTO;

namespace AffarsLager;

public sealed record BokningspostDTO
{
    public int BokningsradID { get; init; }
    public string Radtyp { get; init; } = string.Empty;
    public string Beskrivning { get; init; } = string.Empty;
    public decimal Antal { get; init; }
    public decimal Enhetspris { get; init; }
    public decimal RabattBelopp { get; init; }
    public decimal Belopp { get; init; }
    public string Status { get; init; } = string.Empty;

    // Skiljer gruppskidskola från privatlektion utan att tolka beskrivningstext.
    public string Skidskoletyp { get; init; } = string.Empty;

    // Används för att upptäcka om posten ändrats efter hämtningen.
    public byte[] RowVersion { get; init; } = Array.Empty<byte>();
}

public sealed partial class BokningsinnehallService
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;
    private readonly InloggadAnvandare? _inloggadAnvandare;

    public BokningsinnehallService(
        IDbContextFactory<SkiCenterDbContext> contextFactory,
        InloggadAnvandare? anvandare = null)
    {
        _contextFactory = contextFactory;
        _inloggadAnvandare = anvandare;
    }

    // Hämtar alla tjänster under samma bokning, även avbokade poster.
    public async Task<List<BokningspostDTO>> HamtaPosterAsync(
        int bokningId)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravUnderlagsbehorighetAsync(
            context, Behorighet.LasaBokningar);

        return await context.Bokningsrads
            .AsNoTracking()
            .Where(rad => rad.BokningID == bokningId)
            .OrderBy(rad => rad.BokningsradID)
            .Select(rad => new BokningspostDTO
            {
                BokningsradID = rad.BokningsradID,
                Radtyp = rad.Radtyp,
                Beskrivning = rad.Beskrivning,
                Antal = rad.Antal,
                Enhetspris = rad.Enhetspris,
                RabattBelopp = rad.RabattBelopp,
                Belopp = rad.Radbelopp ??
                    (rad.Antal * rad.Enhetspris - rad.RabattBelopp),
                Status = rad.Status,
                RowVersion = rad.RowVersion,

                Skidskoletyp = rad.Radtyp == "SKIDSKOLA"
                    ? (rad.Skidskoledeltagandes
                        .Select(d => d.Skidskoletillfalle.Typ)
                        .FirstOrDefault() ?? string.Empty)
                    : string.Empty
            })
            .ToListAsync();
    }

    // Hämtar kundens bokningar som kan kompletteras med fler tjänster.
    public async Task<List<BokningsvalDTO>> HamtaValbaraBokningarAsync(
        int kundId)
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravUnderlagsbehorighetAsync(
            context, Behorighet.LasaBokningar);

        return await context.Boknings
            .AsNoTracking()
            .Where(bokning =>
                bokning.KundID == kundId &&
                bokning.Kund.Aktiv &&
                (bokning.Bokningsstatus == "UTKAST" ||
                 bokning.Bokningsstatus == "PRELIMINAR" ||
                 bokning.Bokningsstatus == "BEKRAFTAD" ||
                 bokning.Bokningsstatus == "INCHECKAD"))
            .OrderByDescending(bokning => bokning.SkapadDatum)
            .ThenByDescending(bokning => bokning.BokningID)
            .Select(bokning => new BokningsvalDTO
            {
                BokningID = bokning.BokningID,
                KundID = bokning.KundID,
                Bokningsnummer = bokning.Bokningsnummer,
                Status = bokning.Bokningsstatus,
                SkapadDatum = bokning.SkapadDatum
            })
            .ToListAsync();
    }

    // Själva avbokningen och resursfrigöringen ligger i avbokningstjänsten.
    public Task<(bool Lyckades, string Meddelande)> AvbokaPostAsync(
        int bokningId,
        int bokningsradId,
        byte[] rowVersion)
    {
        var service = new BokningspostAvbokningsService(
            _contextFactory,
            _inloggadAnvandare);

        return service.AvbokaPostAsync(
            bokningId,
            bokningsradId,
            rowVersion);
    }

    // Hämtar ett aktuellt underlag utan att spara eller ändra bokningen.
    public async Task<FaktureringsunderlagDTO> HamtaFaktureringsunderlagAsync(
        int bokningId)
    {
        if (bokningId <= 0)
            throw new ArgumentException("Välj en giltig bokning.");

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravUnderlagsbehorighetAsync(
            context, Behorighet.LasaFaktureringsunderlag);

        // Läs bokningen och kunduppgifterna inom samma transaktion.
        var bokning = await context.Boknings
            .AsNoTracking()
            .AsSingleQuery()
            .Include(b => b.Kund)
                .ThenInclude(k => k.Privatkund)
            .Include(b => b.Kund)
                .ThenInclude(k => k.Foretagskund)
            .Include(b => b.Betalningsplan)
            .Include(b => b.Bokningsrads)
                .ThenInclude(r => r.Artikel)
            .SingleOrDefaultAsync(b => b.BokningID == bokningId);

        if (bokning == null)
            throw new InvalidOperationException("Bokningen hittades inte.");

        if (bokning.Bokningsstatus == "AVBOKAD")
            throw new InvalidOperationException(
                "En avbokad bokning kan inte användas för detta underlag.");

        if (bokning.Betalningsplan == null)
            throw new InvalidOperationException(
                "Bokningen saknar betalningsplan.");

        var rader = new List<FaktureringsradDTO>();

        foreach (var rad in bokning.Bokningsrads
            .Where(r => r.Status == "AKTIV")
            .OrderBy(r => r.BokningsradID))
        {
            if (rad.MomsProcent < 0m || rad.MomsProcent > 100m)
                throw new InvalidOperationException(
                    $"Post {rad.BokningsradID} har en ogiltig momssats.");

            decimal belopp = decimal.Round(
                rad.Radbelopp ??
                    (rad.Antal * rad.Enhetspris - rad.RabattBelopp),
                2,
                MidpointRounding.AwayFromZero);

            if (belopp < 0m)
                throw new InvalidOperationException(
                    $"Post {rad.BokningsradID} har ett negativt belopp.");

            // Priset inkluderar moms. Använd radens sparade momssats.
            decimal moms = decimal.Round(
                belopp * rad.MomsProcent / (100m + rad.MomsProcent),
                2,
                MidpointRounding.AwayFromZero);

            rader.Add(new FaktureringsradDTO
            {
                BokningsradID = rad.BokningsradID,
                ArtikelID = rad.ArtikelID,
                Artikelkod = rad.Artikel.Artikelkod,
                Beskrivning = rad.Beskrivning,
                Antal = rad.Antal,
                EnhetsprisInklusiveMoms = rad.Enhetspris,
                RabattProcent = rad.RabattProcent,
                RabattBelopp = rad.RabattBelopp,
                BeloppInklusiveMoms = belopp,
                MomsProcent = rad.MomsProcent,
                MomsBelopp = moms,
                BeloppExklusiveMoms = belopp - moms
            });
        }

        if (rader.Count == 0)
            throw new InvalidOperationException(
                "Bokningen saknar aktiva bokningsposter.");

        // Skyddet ligger ännu utanför bokningsraderna.
        // Behandlas som en separat momsfri försäkringstjänst.
        if (bokning.Avbestallningsskydd)
        {
            rader.Add(new FaktureringsradDTO
            {
                Artikelkod = "TILL_AVBEST",
                Beskrivning = "Avbeställningsskydd (momsfri försäkringstjänst)",
                Antal = 1m,
                EnhetsprisInklusiveMoms = 300m,
                BeloppInklusiveMoms = 300m,
                MomsProcent = 0m,
                MomsBelopp = 0m,
                BeloppExklusiveMoms = 300m
            });
        }

        var kund = bokning.Kund;
        bool momsKomplett = rader.All(r => r.MomsBelopp.HasValue);
        decimal total = rader.Sum(r => r.BeloppInklusiveMoms);
        decimal? momsTotal = momsKomplett
            ? rader.Sum(r => r.MomsBelopp!.Value)
            : null;

        return new FaktureringsunderlagDTO
        {
            BokningID = bokning.BokningID,
            Bokningsnummer = bokning.Bokningsnummer,
            Bokningsstatus = bokning.Bokningsstatus,
            HamtningsdatumUtc = DateTime.UtcNow,
            KundID = kund.KundID,
            Kundnummer = kund.Kundnummer,
            Kundnamn = kund.Kundtyp == "P"
                ? $"{kund.Privatkund?.Fornamn} {kund.Privatkund?.Efternamn}".Trim()
                : kund.Foretagskund?.Foretagsnamn ?? string.Empty,
            Organisationsnummer =
                kund.Foretagskund?.Organisationsnummer ?? string.Empty,
            Adress = kund.Adress ?? string.Empty,
            Postnummer = kund.Postnummer ?? string.Empty,
            Ort = kund.Ort ?? string.Empty,
            Epost = kund.Epost ?? string.Empty,
            Rader = rader.AsReadOnly(),
            RabattTotal = rader.Sum(r => r.RabattBelopp),
            TotalInklusiveMoms = total,
            MomsTotal = momsTotal,
            TotalExklusiveMoms = momsTotal.HasValue
                ? total - momsTotal.Value
                : null,
            SparatTotalbelopp = bokning.Betalningsplan.Totalbelopp,
            MomsKomplett = momsKomplett
        };
    }

    // Sparar en ny prisversion. Tidigare underlag lämnas oförändrade.
    public async Task<(int UnderlagID, string Underlagsnummer, int Version)>
        SparaFaktureringsunderlagAsync(
            int bokningId,
            int skapadAvAnvandareId,
            Guid begaranId)
    {
        if (bokningId <= 0 ||
            skapadAvAnvandareId <= 0 ||
            begaranId == Guid.Empty)
        {
            throw new ArgumentException(
                "Bokning, inloggad användare och begärans ID krävs.");
        }

        // Samma ID ska återanvändas vid återförsök av samma sparning.
        string nummer = "FU-" + begaranId.ToString("N")[..27];

        await using var strategyContext =
            await _contextFactory.CreateDbContextAsync();

        var strategy = strategyContext.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var context =
                await _contextFactory.CreateDbContextAsync();

            await using var transaction =
                await context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            await KravUnderlagsbehorighetAsync(
                context,
                Behorighet.LasaFaktureringsunderlag,
                skapadAvAnvandareId);

            var befintligt = await context.Faktureringsunderlags
                .AsNoTracking()
                .SingleOrDefaultAsync(u => u.Underlagsnummer == nummer);

            if (befintligt != null)
            {
                if (befintligt.BokningID != bokningId ||
                    befintligt.SkapadAvAnvandareID != skapadAvAnvandareId)
                {
                    throw new InvalidOperationException(
                        "Begärans ID används redan för ett annat underlag.");
                }

                return (
                    befintligt.FaktureringsunderlagID,
                    befintligt.Underlagsnummer,
                    befintligt.Version);
            }

            bool aktivAnvandare = await context.Anvandares.AnyAsync(a =>
                a.AnvandareID == skapadAvAnvandareId && a.Aktiv);

            if (!aktivAnvandare)
            {
                throw new InvalidOperationException(
                    "Den inloggade användaren är inte aktiv.");
            }

            // Läs på nytt inom transaktionen, inte från gamla skärmbelopp.
            var bokning = await context.Boknings
                .AsNoTracking()
                .AsSingleQuery()
                .Include(b => b.Kund)
                    .ThenInclude(k => k.Privatkund)
                .Include(b => b.Kund)
                    .ThenInclude(k => k.Foretagskund)
                .Include(b => b.Betalningsplan)
                .Include(b => b.Bokningsrads)
                    .ThenInclude(r => r.Artikel)
                .SingleOrDefaultAsync(b => b.BokningID == bokningId);

            if (bokning == null)
                throw new InvalidOperationException("Bokningen hittades inte.");

            if (bokning.Bokningsstatus != "BEKRAFTAD" &&
                bokning.Bokningsstatus != "INCHECKAD" &&
                bokning.Bokningsstatus != "SLUTFORD")
            {
                throw new InvalidOperationException(
                    "Bokningen måste vara bekräftad, incheckad eller slutförd.");
            }

            if (bokning.Betalningsplan == null ||
                bokning.Betalningsplan.Status == "MAKULERAD")
            {
                throw new InvalidOperationException(
                    "En giltig betalningsplan krävs.");
            }

            int senasteVersion = await context.Faktureringsunderlags
                .Where(u => u.BokningID == bokningId)
                .MaxAsync(u => (int?)u.Version) ?? 0;

            var kund = bokning.Kund
                ?? throw new InvalidOperationException(
                    "Bokningens kunduppgifter kunde inte hämtas. " +
                    "Inget nytt underlag har sparats.");

            string kundnamn = kund.Kundtyp == "P"
                ? $"{kund.Privatkund?.Fornamn} {kund.Privatkund?.Efternamn}".Trim()
                : kund.Foretagskund?.Foretagsnamn ?? string.Empty;

            if (string.IsNullOrWhiteSpace(kund.Kundnummer) ||
                string.IsNullOrWhiteSpace(kundnamn))
            {
                throw new InvalidOperationException(
                    "Kundnummer och kundnamn krävs för att spara underlaget.");
            }

            var underlag = new Faktureringsunderlag
            {
                BokningID = bokningId,
                Underlagsnummer = nummer,
                Version = checked(senasteVersion + 1),
                SkapadDatum = DateTime.UtcNow,
                SkapadAvAnvandareID = skapadAvAnvandareId,
                Status = "SKAPAT",

                // Kunduppgifterna fryses tillsammans med denna underlagsversion.
                KundIDSnapshot = kund.KundID,
                KundnummerSnapshot = kund.Kundnummer,
                KundtypSnapshot = kund.Kundtyp,
                KundnamnSnapshot = kundnamn,
                OrganisationsnummerSnapshot =
                    kund.Foretagskund?.Organisationsnummer,
                KontaktpersonSnapshot = kund.Foretagskund?.Kontaktperson,
                AdressSnapshot = kund.Adress,
                PostnummerSnapshot = kund.Postnummer,
                OrtSnapshot = kund.Ort,
                EpostSnapshot = kund.Epost,
                TelefonnummerSnapshot = kund.Telefonnummer
            };

            foreach (var rad in bokning.Bokningsrads
                .Where(r => r.Status == "AKTIV")
                .OrderBy(r => r.BokningsradID))
            {
                decimal belopp = decimal.Round(
                    rad.Radbelopp ??
                        (rad.Antal * rad.Enhetspris - rad.RabattBelopp),
                    2,
                    MidpointRounding.AwayFromZero);

                if (rad.Antal <= 0m ||
                    rad.Enhetspris < 0m ||
                    rad.RabattBelopp < 0m ||
                    rad.RabattProcent < 0m ||
                    rad.RabattProcent > 100m ||
                    rad.MomsProcent < 0m ||
                    rad.MomsProcent > 100m ||
                    belopp < 0m)
                {
                    throw new InvalidOperationException(
                        $"Post {rad.BokningsradID} har ogiltiga belopp.");
                }

                decimal moms = decimal.Round(
                    belopp * rad.MomsProcent / (100m + rad.MomsProcent),
                    2,
                    MidpointRounding.AwayFromZero);

                underlag.Fakturarads.Add(new Fakturarad
                {
                    BokningsradID = rad.BokningsradID,
                    ArtikelID = rad.ArtikelID,
                    Artikelkod = rad.Artikel.Artikelkod,
                    Beskrivning = rad.Beskrivning,
                    Antal = rad.Antal,
                    Enhetspris = rad.Enhetspris,
                    RabattProcent = rad.RabattProcent,
                    RabattBelopp = rad.RabattBelopp,
                    MomsProcent = rad.MomsProcent,
                    MomsBelopp = moms,
                    Radbelopp = belopp
                });
            }

            if (underlag.Fakturarads.Count == 0)
            {
                throw new InvalidOperationException(
                    "Bokningen saknar aktiva poster.");
            }

            // Skyddet ligger ännu utanför bokningsraderna och är momsfritt.
            if (bokning.Avbestallningsskydd)
            {
                underlag.Fakturarads.Add(new Fakturarad
                {
                    Artikelkod = "TILL_AVBEST",
                    Beskrivning =
                        "Avbeställningsskydd (momsfri försäkringstjänst)",
                    Antal = 1m,
                    Enhetspris = 300m,
                    Radbelopp = 300m,
                    MomsProcent = 0m,
                    MomsBelopp = 0m
                });
            }

            underlag.RabattTotal =
                underlag.Fakturarads.Sum(r => r.RabattBelopp);

            underlag.MomsTotal =
                underlag.Fakturarads.Sum(r => r.MomsBelopp);

            underlag.Totalbelopp =
                underlag.Fakturarads.Sum(r => r.Radbelopp);

            if (underlag.Totalbelopp != bokning.Betalningsplan.Totalbelopp)
            {
                throw new InvalidOperationException(
                    "Underlaget stämmer inte med betalningsplanen. " +
                    "Ingen sparning gjordes.");
            }

            if (underlag.Totalbelopp > 9999999999.99m ||
                underlag.RabattTotal > 9999999999.99m ||
                underlag.MomsTotal > 9999999999.99m)
            {
                throw new InvalidOperationException(
                    "Beloppen överstiger databasens tillåtna gräns.");
            }

            context.Faktureringsunderlags.Add(underlag);

            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            return (
                underlag.FaktureringsunderlagID,
                underlag.Underlagsnummer,
                underlag.Version);
        });
    }

    // Läser sparade versioner och deras historiska priser, rabatter och moms.
    public async Task<List<SparatFaktureringsunderlagDTO>>
        HamtaSparadeFaktureringsunderlagAsync(int bokningId)
    {
        if (bokningId <= 0)
            throw new ArgumentException("Välj en giltig bokning.");

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravUnderlagsbehorighetAsync(
            context, Behorighet.LasaFaktureringsunderlag);

        var underlag = await context.Faktureringsunderlags
            .AsNoTracking()
            .AsSingleQuery()
            .Include(u => u.Fakturarads)
            .Where(u => u.BokningID == bokningId)
            .OrderByDescending(u => u.Version)
            .ToListAsync();

        return underlag.Select(u => new SparatFaktureringsunderlagDTO
        {
            FaktureringsunderlagID = u.FaktureringsunderlagID,
            BokningID = u.BokningID,
            Underlagsnummer = u.Underlagsnummer,
            Version = u.Version,
            SkapadDatum = u.SkapadDatum,
            Status = u.Status,
            RabattTotal = u.RabattTotal,
            MomsTotal = u.MomsTotal,
            Totalbelopp = u.Totalbelopp,
            KundIDSnapshot = u.KundIDSnapshot,
            KundnummerSnapshot = u.KundnummerSnapshot,
            KundtypSnapshot = u.KundtypSnapshot,
            KundnamnSnapshot = u.KundnamnSnapshot,
            OrganisationsnummerSnapshot = u.OrganisationsnummerSnapshot,
            KontaktpersonSnapshot = u.KontaktpersonSnapshot,
            AdressSnapshot = u.AdressSnapshot,
            PostnummerSnapshot = u.PostnummerSnapshot,
            OrtSnapshot = u.OrtSnapshot,
            EpostSnapshot = u.EpostSnapshot,
            TelefonnummerSnapshot = u.TelefonnummerSnapshot,

            Rader = u.Fakturarads
                .OrderBy(r => r.FakturaradID)
                .Select(r => new FaktureringsradDTO
                {
                    BokningsradID = r.BokningsradID,
                    ArtikelID = r.ArtikelID,
                    Artikelkod = r.Artikelkod,
                    Beskrivning = r.Beskrivning,
                    Antal = r.Antal,
                    EnhetsprisInklusiveMoms = r.Enhetspris,
                    RabattProcent = r.RabattProcent,
                    RabattBelopp = r.RabattBelopp,
                    MomsProcent = r.MomsProcent,
                    MomsBelopp = r.MomsBelopp,
                    BeloppInklusiveMoms = r.Radbelopp,
                    BeloppExklusiveMoms = r.Radbelopp - r.MomsBelopp
                })
                .ToList()
                .AsReadOnly()
        }).ToList();
    }

    // Hämtar endast översiktsuppgifter, inte alla fakturarader.
    public async Task<List<FaktureringsoversiktDTO>>
        HamtaFaktureringsoversiktAsync()
    {
        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravUnderlagsbehorighetAsync(
            context, Behorighet.LasaFaktureringsunderlag);

        return await context.Faktureringsunderlags
            .AsNoTracking()
            .OrderByDescending(u => u.SkapadDatum)
            .ThenByDescending(u => u.FaktureringsunderlagID)
            .Select(u => new FaktureringsoversiktDTO
            {
                FaktureringsunderlagID = u.FaktureringsunderlagID,
                BokningID = u.BokningID,
                Bokningsnummer = u.Bokning.Bokningsnummer,
                Underlagsnummer = u.Underlagsnummer,
                Version = u.Version,
                SkapadDatum = u.SkapadDatum,
                Status = u.Status,
                KundnummerSnapshot = u.KundnummerSnapshot,
                KundnamnSnapshot = u.KundnamnSnapshot,
                Totalbelopp = u.Totalbelopp
            })
            .ToListAsync();
    }

    // PB-035: Registrerar en genomförd JSON-export i databasen.
    public async Task<int> RegistreraFakturaexportAsync(
        int faktureringsunderlagId,
        string filnamn,
        string filhash,
        int? exporteradAvAnvandareId = null)
    {
        if (faktureringsunderlagId <= 0)
        {
            throw new ArgumentException(
                "Ett giltigt faktureringsunderlag krävs.");
        }

        filnamn = (filnamn ?? string.Empty).Trim();
        filhash = (filhash ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(filnamn))
        {
            throw new ArgumentException(
                "Filnamn måste anges.");
        }

        if (filnamn.Length > 260)
        {
            throw new ArgumentException(
                "Filnamnet är för långt.");
        }

        if (string.IsNullOrWhiteSpace(filhash))
        {
            throw new ArgumentException(
                "Filens hashvärde saknas.");
        }

        if (filhash.Length > 128)
        {
            throw new ArgumentException(
                "Filens hashvärde är för långt.");
        }

        if (exporteradAvAnvandareId.HasValue &&
            exporteradAvAnvandareId.Value <= 0)
        {
            throw new ArgumentException(
                "Användar-ID är ogiltigt.");
        }

        await using var context =
            await _contextFactory.CreateDbContextAsync();

        await KravUnderlagsbehorighetAsync(
            context,
            Behorighet.ExporteraFaktureringsunderlag,
            exporteradAvAnvandareId);

        exporteradAvAnvandareId = _inloggadAnvandare!.AnvandareID;

        var underlag = await context.Faktureringsunderlags
            .SingleOrDefaultAsync(u =>
                u.FaktureringsunderlagID ==
                faktureringsunderlagId);

        if (underlag == null)
        {
            throw new InvalidOperationException(
                "Faktureringsunderlaget finns inte längre.");
        }

        if (underlag.Status == "MAKULERAT")
        {
            throw new InvalidOperationException(
                "Ett makulerat faktureringsunderlag kan inte exporteras.");
        }

        if (exporteradAvAnvandareId.HasValue)
        {
            bool aktivAnvandare = await context.Anvandares
                .AnyAsync(a =>
                    a.AnvandareID ==
                        exporteradAvAnvandareId.Value &&
                    a.Aktiv);

            if (!aktivAnvandare)
            {
                throw new InvalidOperationException(
                    "Den exporterande användaren är inte aktiv.");
            }
        }

        var export = new Fakturaexport
        {
            FaktureringsunderlagID =
                faktureringsunderlagId,

            Filnamn = filnamn,
            Filformat = "JSON",
            ExporteradDatum = DateTime.UtcNow,

            ExporteradAvAnvandareID =
                exporteradAvAnvandareId,

            Status = "SKAPAD",
            Filhash = filhash,
            Felmeddelande = null
        };

        context.Fakturaexports.Add(export);

        // Underlaget visas därefter som exporterat i faktureringsvyn.
        underlag.Status = "EXPORTERAT";

        await context.SaveChangesAsync();

        return export.FakturaexportID;
    }
}