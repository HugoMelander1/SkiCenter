using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AffärsLager.DTO;
using DataLager;
using EntitetsLager.Database;
using Microsoft.EntityFrameworkCore;

namespace AffarsLager;

public sealed partial class UtrustningsService
{
    private readonly UtrustningsRepository _repository;
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;
    private readonly InloggadAnvandare? _inloggadAnvandare;

    public UtrustningsService(
        UtrustningsRepository repository,
        IDbContextFactory<SkiCenterDbContext> contextFactory,
        InloggadAnvandare? anvandare)
    {
        _repository = repository;
        _contextFactory = contextFactory;
        _inloggadAnvandare = anvandare;
    }

    private async Task KontrolleraUtrustningsbehorighetAsync(
        Behorighet behorighet = Behorighet.HanteraUtrustning,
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
            throw new UnauthorizedAccessException(
                "Du saknar behörighet att hantera utrustning.");
        }
    }

    #region Kunduppgifter

    public record UtrustningsKundDTO
    {
        public int KundID { get; init; }
        public string Kundnummer { get; init; } = string.Empty;
        public string Namn { get; init; } = string.Empty;
    }

    public async Task<List<UtrustningsKundDTO>> HamtaKunderAsync()
    {
        await KontrolleraUtrustningsbehorighetAsync();

        var kunder = await _repository.HamtaKunderAsync();

        return kunder.Select(kund => new UtrustningsKundDTO
        {
            KundID = kund.KundID,
            Kundnummer = kund.Kundnummer,

            Namn = kund.Kundtyp == "P"
                ? $"{kund.Privatkund?.Fornamn} {kund.Privatkund?.Efternamn}".Trim()
                : kund.Foretagskund?.Foretagsnamn ?? "Företag"
        }).ToList();
    }

    #endregion

    #region Hämta och sök utrustning

    public async Task<List<Utrustningstyp>> HamtaTyperAsync()
    {
        await KontrolleraUtrustningsbehorighetAsync();

        return await _repository.HamtaTyperAsync();
    }

    public async Task<List<Utrustningsenhet>> SokAsync(string soktext)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        return await _repository.SokAsync(soktext);
    }

    public async Task<List<Utrustningsenhet>> HamtaLedigaEnheterAsync(
        DateTime franDatum,
        DateTime tillDatum,
        int? exkluderaUthyrningId = null)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        if (exkluderaUthyrningId.HasValue &&
            exkluderaUthyrningId.Value <= 0)
        {
            throw new ArgumentException(
                "Uthyrningens ID är ogiltigt.");
        }

        return await _repository.HamtaLedigaEnheterAsync(
            franDatum,
            tillDatum,
            exkluderaUthyrningId);
    }

    #endregion

    #region Skapa uthyrningsbokning

    public async Task<(string Bokningsnummer, decimal Totalbelopp)>
    SkapaUthyrningsbokningAsync(
        int kundId,
        int utrustningsenhetId,
        DateTime franDatum,
        DateTime tillDatum,
        int? befintligBokningId = null)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        if (kundId <= 0)
        {
            throw new ArgumentException(
                "Välj en kund.");
        }

        if (utrustningsenhetId <= 0)
        {
            throw new ArgumentException(
                "Välj en utrustningsenhet.");
        }

        if (franDatum.Date < DateTime.Today)
        {
            throw new ArgumentException(
                "Hyresperiodens startdatum får inte ligga före dagens datum.");
        }

        if (franDatum >= tillDatum)
        {
            throw new ArgumentException(
                "Slutdatum måste vara efter startdatum.");
        }

        if (befintligBokningId.HasValue &&
            befintligBokningId.Value <= 0)
        {
            throw new ArgumentException(
                "Välj en giltig bokning.");
        }

        return await _repository.SkapaUthyrningsbokningAsync(
            kundId,
            utrustningsenhetId,
            franDatum,
            tillDatum,
            _inloggadAnvandare!.AnvandareID,
            befintligBokningId);
    }

    #endregion

    #region Ändra uthyrningsbokning

    public async Task<UtrustningspostDTO> HamtaUthyrningspostAsync(
        int bokningId,
        int bokningsradId)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        if (bokningId <= 0 || bokningsradId <= 0)
        {
            throw new ArgumentException(
                "Välj en bokning och en utrustningspost.");
        }

        var rad = await _repository.HamtaUthyrningspostAsync(
            bokningId,
            bokningsradId);

        if (rad == null || rad.Status != "AKTIV")
        {
            throw new InvalidOperationException(
                "En aktiv utrustningspost kunde inte hittas.");
        }

        if (rad.Bokning.Bokningsstatus != "UTKAST" &&
            rad.Bokning.Bokningsstatus != "PRELIMINAR" &&
            rad.Bokning.Bokningsstatus != "BEKRAFTAD" &&
            rad.Bokning.Bokningsstatus != "INCHECKAD")
        {
            throw new InvalidOperationException(
                "Utrustningen kan inte ändras i bokningens nuvarande status.");
        }

        var uthyrning = rad.Uthyrning;

        if (uthyrning == null ||
            uthyrning.Status != "RESERVERAD" ||
            uthyrning.UthyrdUtrustningsenhets.Count != 1)
        {
            throw new InvalidOperationException(
                "Ändringen kräver en reserverad uthyrning med exakt ett exemplar.");
        }

        var koppling =
            uthyrning.UthyrdUtrustningsenhets.Single();

        if (uthyrning.FranDatumTid <= DateTime.Now ||
            koppling.Status != "RESERVERAD" ||
            koppling.UtlamnadDatumTid.HasValue ||
            koppling.AterlamnadDatumTid.HasValue)
        {
            throw new InvalidOperationException(
                "Påbörjad uthyrning eller utlämnad utrustning kan inte ändras här.");
        }

        return new UtrustningspostDTO
        {
            BokningID = rad.BokningID,
            BokningsradID = rad.BokningsradID,
            KundID = rad.Bokning.KundID,
            Bokningsnummer = rad.Bokning.Bokningsnummer,
            UthyrningID = uthyrning.UthyrningID,
            UtrustningsenhetID = koppling.UtrustningsenhetID,
            Inventarienummer =
                koppling.Utrustningsenhet.Inventarienummer,
            Kategori =
                koppling.Utrustningsenhet.Utrustningstyp.Kategori,
            FranDatum = uthyrning.FranDatumTid,
            TillDatum = uthyrning.TillDatumTid,
            Radbelopp = rad.Radbelopp ??
                (rad.Antal * rad.Enhetspris - rad.RabattBelopp),
            RowVersion = rad.RowVersion.ToArray()
        };
    }

    public async Task<(string Bokningsnummer, decimal Totalbelopp)>
        UppdateraUthyrningsbokningAsync(
            int bokningId,
            int bokningsradId,
            int utrustningsenhetId,
            DateTime franDatum,
            DateTime tillDatum,
            byte[] rowVersion)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        return await _repository.UppdateraUthyrningsbokningAsync(
            bokningId,
            bokningsradId,
            utrustningsenhetId,
            franDatum,
            tillDatum,
            rowVersion);
    }

    #endregion

    #region Registrera utrustning

    public async Task RegistreraAsync(
        int utrustningstypID,
        string inventarienummer,
        string langdText,
        string storlek)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        if (utrustningstypID <= 0)
        {
            throw new ArgumentException(
                "Välj en utrustningstyp.");
        }

        if (string.IsNullOrWhiteSpace(inventarienummer))
        {
            throw new ArgumentException(
                "Ange inventarienummer.");
        }

        inventarienummer = inventarienummer.Trim();

        if (inventarienummer.Length > 30)
        {
            throw new ArgumentException(
                "Inventarienumret får innehålla högst 30 tecken.");
        }

        string? valdStorlek = string.IsNullOrWhiteSpace(storlek)
            ? null
            : storlek.Trim();

        if (valdStorlek is not null && valdStorlek.Length > 20)
        {
            throw new ArgumentException(
                "Storleken får innehålla högst 20 tecken.");
        }

        short? langdCm = null;

        if (!string.IsNullOrWhiteSpace(langdText))
        {
            if (!short.TryParse(langdText.Trim(), out short langd) ||
                langd <= 0)
            {
                throw new ArgumentException(
                    "Längden ska vara ett positivt heltal i centimeter.");
            }

            langdCm = langd;
        }

        var enhet = new Utrustningsenhet
        {
            UtrustningstypID = utrustningstypID,
            Inventarienummer = inventarienummer,
            LangdCm = langdCm,
            Storlek = valdStorlek,
            Status = "TILLGANGLIG",
            Aktiv = true
        };

        await _repository.RegistreraAsync(enhet);
    }

    #endregion

    #region Ändra utrustningsstatus – PB-026

    public async Task AndraUtrustningsstatusAsync(
        int utrustningsenhetId,
        string nyStatus)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        if (utrustningsenhetId <= 0)
        {
            throw new ArgumentException(
                "Välj en giltig utrustningsenhet.");
        }

        if (nyStatus != "TRASIG" &&
            nyStatus != "SERVICE" &&
            nyStatus != "TILLGANGLIG")
        {
            throw new ArgumentException(
                "Status måste vara TRASIG, SERVICE eller TILLGANGLIG.");
        }

        await _repository.AndraUtrustningsstatusAsync(
            utrustningsenhetId,
            nyStatus);
    }

    #endregion

    #region Utlämning och återlämning – PB-024 / PB-025

    public async Task LamnaUtUtrustningAsync(
        int uthyrningId,
        int utrustningsenhetId)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        if (utrustningsenhetId <= 0)
        {
            throw new ArgumentException(
                "Välj ett giltigt utrustningsexemplar.");
        }

        await _repository.RegistreraUtlamningAsync(
            uthyrningId,
            utrustningsenhetId);
    }

    public async Task AterlamnaUtrustningAsync(
        int uthyrningId,
        int utrustningsenhetId)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        if (utrustningsenhetId <= 0)
        {
            throw new ArgumentException(
                "Välj ett giltigt utrustningsexemplar.");
        }

        await _repository.RegistreraAterlamningAsync(
            uthyrningId,
            utrustningsenhetId);
    }

    #endregion
}