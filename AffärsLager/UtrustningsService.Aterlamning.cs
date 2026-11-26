using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AffarsLager;

public sealed record AterlamningskundDTO
{
    public int KundID { get; init; }
    public string Kundnummer { get; init; } = string.Empty;
    public string Namn { get; init; } = string.Empty;
    public string Visning => Kundnummer + " – " + Namn;
}

public sealed record AterlamningsbokningDTO
{
    public int BokningID { get; init; }
    public int KundID { get; init; }
    public string Bokningsnummer { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTime SkapadDatum { get; init; }
    public decimal? Totalbelopp { get; init; }

    // Null betyder att utrustningsuppgifterna ännu inte hämtats.
    public int? AntalUte { get; init; }
    public int? AntalForsenade { get; init; }

    public string Visning => Bokningsnummer + " | " + Status;
}

public sealed record AterlamningspostDTO
{
    public int KundID { get; init; }
    public int BokningID { get; init; }
    public string Bokningsnummer { get; init; } = string.Empty;
    public string Bokningsstatus { get; init; } = string.Empty;
    public int UthyrningID { get; init; }
    public int UtrustningsenhetID { get; init; }
    public string Inventarienummer { get; init; } = string.Empty;
    public string Utrustning { get; init; } = string.Empty;
    public DateTime FranDatum { get; init; }
    public DateTime TillDatum { get; init; }
    public DateTime? UtlamnadDatum { get; init; }
    public bool ArForsenad { get; init; }

    public string Aterlamningsstatus =>
        ArForsenad ? "FÖRSENAD" : "Utlämnad";
}

public sealed partial class UtrustningsService
{
    public async Task<List<AterlamningskundDTO>>
        SokAterlamningskunderAsync(string? soktext)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        var kunder =
            await _repository.SokKunderForAterlamningAsync(soktext);

        return kunder.Select(k => new AterlamningskundDTO
        {
            KundID = k.KundID,
            Kundnummer = k.Kundnummer,

            Namn = k.Kundtyp == "P"
                ? $"{k.Privatkund?.Fornamn} {k.Privatkund?.Efternamn}".Trim()
                : k.Foretagskund?.Foretagsnamn ?? "Företag"
        }).ToList();
    }

    public async Task<List<AterlamningsbokningDTO>>
        HamtaAterlamningsbokningarAsync(int kundId)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        if (kundId <= 0)
        {
            throw new ArgumentException("Välj en kund.");
        }

        var bokningar =
            await _repository.HamtaKundensBokningarForAterlamningAsync(
                kundId);

        return bokningar.Select(b => new AterlamningsbokningDTO
        {
            BokningID = b.BokningID,
            KundID = b.KundID,
            Bokningsnummer = b.Bokningsnummer,
            Status = b.Bokningsstatus,
            SkapadDatum = b.SkapadDatum,
            Totalbelopp = b.Betalningsplan?.Totalbelopp
        }).ToList();
    }

    public async Task<List<AterlamningspostDTO>>
        HamtaAterlamningsposterAsync(int kundId)
    {
        await KontrolleraUtrustningsbehorighetAsync();

        if (kundId <= 0)
        {
            throw new ArgumentException("Välj en kund.");
        }

        var poster =
            await _repository.HamtaKundensUtelamnadeAsync(kundId);

        DateTime nu = DateTime.Now;

        return poster.Select(k => new AterlamningspostDTO
        {
            KundID = kundId,
            BokningID = k.Uthyrning.Bokningsrad.BokningID,

            Bokningsnummer =
                k.Uthyrning.Bokningsrad.Bokning.Bokningsnummer,

            Bokningsstatus =
                k.Uthyrning.Bokningsrad.Bokning.Bokningsstatus,

            UthyrningID = k.UthyrningID,
            UtrustningsenhetID = k.UtrustningsenhetID,
            Inventarienummer = k.Utrustningsenhet.Inventarienummer,
            Utrustning = k.Utrustningsenhet.Utrustningstyp.Namn,
            FranDatum = k.Uthyrning.FranDatumTid,
            TillDatum = k.Uthyrning.TillDatumTid,
            UtlamnadDatum = k.UtlamnadDatumTid,
            ArForsenad = k.Uthyrning.TillDatumTid < nu
        }).ToList();
    }
}