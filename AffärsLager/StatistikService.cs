using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AffärsLager.DTO;
using DataLager;
using Microsoft.EntityFrameworkCore;

namespace AffarsLager;

public class StatistikService
{
    private readonly IDbContextFactory<SkiCenterDbContext> _contextFactory;

    private readonly InloggadAnvandare? _inloggadAnvandare;

    public StatistikService(
        IDbContextFactory<SkiCenterDbContext> contextFactory,
        InloggadAnvandare? anvandare = null)
    {
        _contextFactory = contextFactory;
        _inloggadAnvandare = anvandare;
    }

    private async Task KravStatistikbehorighetAsync(SkiCenterDbContext db)
    {
        if (_inloggadAnvandare == null ||
            _inloggadAnvandare.AnvandareID <= 0)
        {
            throw new UnauthorizedAccessException(
                "En giltig inloggad användare krävs.");
        }

        string? roll = await db.Anvandares.AsNoTracking()
            .Where(a =>
                a.AnvandareID == _inloggadAnvandare.AnvandareID &&
                a.Aktiv)
            .Select(a => a.Roll.Namn)
            .SingleOrDefaultAsync();

        if (!BehorighetsRegler.HarBehorighet(roll, Behorighet.VisaStatistik))
        {
            throw new UnauthorizedAccessException(
                "Du saknar behörighet att visa statistik och rapporter.");
        }
    }

    public async Task KontrolleraStatistikbehorighetAsync()
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        await KravStatistikbehorighetAsync(db);
    }

    public async Task<List<BoendetypStatistikDTO>> HamtaBoendetyperAsync()
    {
        using var db = await _contextFactory.CreateDbContextAsync();
        await KravStatistikbehorighetAsync(db);
        return await db.Boendetyps
            .Where(b => b.Aktiv)
            .Select(b => new BoendetypStatistikDTO
            {
                BoendetypID = b.BoendetypID,
                Namn = b.Namn
            })
            .OrderBy(b => b.Namn)
            .ToListAsync();
    }

    // PB-040 Beläggning
    public async Task<BelaggningStatistikDTO> BeraknaBelaggningAsync(
        DateTime fran, DateTime till, int? boendetypId = null,
        DateTime? jamforFran = null, DateTime? jamforTill = null)
    {
        using var db = await _contextFactory.CreateDbContextAsync();
        await KravStatistikbehorighetAsync(db);
        int valdaDagar = Math.Max(1, (till.Date - fran.Date).Days);

        var enheterQuery = db.Boendeenhets.Include(e => e.Boendetyp).Where(e => e.Aktiv);
        if (boendetypId.HasValue && boendetypId.Value > 0)
            enheterQuery = enheterQuery.Where(e => e.BoendetypID == boendetypId.Value);

        var enheter = await enheterQuery.ToListAsync();
        var enhetIds = enheter.Select(e => e.BoendeenhetID).ToList();

        var reservationerHuvud = await db.Boendereservations
            .Where(r => enhetIds.Contains(r.BoendeenhetID) && r.Status != "AVBOKAD" &&
                        r.FranDatumTid < till && r.TillDatumTid > fran)
            .ToListAsync();

        var gruppert = enheter.GroupBy(e => e.Boendetyp.Namn);
        var rader = new List<BelaggningRadDTO>();

        int totaltKapacitetDygn = enheter.Count * valdaDagar;
        int totaltBokadeDygnHuvud = 0;
        int totaltBokadeDygnJamfor = 0;

        List<EntitetsLager.Database.Boendereservation> reservationerJamfor = new();
        int jamforDagar = 0;
        if (jamforFran.HasValue && jamforTill.HasValue)
        {
            jamforDagar = Math.Max(1, (jamforTill.Value.Date - jamforFran.Value.Date).Days);
            reservationerJamfor = await db.Boendereservations
                .Where(r => enhetIds.Contains(r.BoendeenhetID) && r.Status != "AVBOKAD" &&
                            r.FranDatumTid < jamforTill.Value && r.TillDatumTid > jamforFran.Value)
                .ToListAsync();
        }

        foreach (var grp in gruppert)
        {
            int antalITyp = grp.Count();
            int typKapacitetHuvud = antalITyp * valdaDagar;
            var typEnhetIds = grp.Select(e => e.BoendeenhetID).ToHashSet();

            int bokadeDygnHuvud = 0;
            foreach (var res in reservationerHuvud.Where(r => typEnhetIds.Contains(r.BoendeenhetID)))
            {
                var overlappStart = res.FranDatumTid > fran ? res.FranDatumTid : fran;
                var overlappSlut = res.TillDatumTid < till ? res.TillDatumTid : till;
                int dygn = (int)(overlappSlut.Date - overlappStart.Date).TotalDays;
                if (dygn > 0) bokadeDygnHuvud += dygn;
            }

            int bokadeDygnJamfor = 0;
            if (jamforDagar > 0)
            {
                foreach (var res in reservationerJamfor.Where(r => typEnhetIds.Contains(r.BoendeenhetID)))
                {
                    var overlappStart = res.FranDatumTid > jamforFran!.Value ? res.FranDatumTid : jamforFran.Value;
                    var overlappSlut = res.TillDatumTid < jamforTill!.Value ? res.TillDatumTid : jamforTill.Value;
                    int dygn = (int)(overlappSlut.Date - overlappStart.Date).TotalDays;
                    if (dygn > 0) bokadeDygnJamfor += dygn;
                }
            }

            totaltBokadeDygnHuvud += bokadeDygnHuvud;
            totaltBokadeDygnJamfor += bokadeDygnJamfor;

            decimal procHuvud = typKapacitetHuvud > 0 ? (decimal)bokadeDygnHuvud / typKapacitetHuvud * 100m : 0m;
            int typKapacitetJamfor = antalITyp * (jamforDagar > 0 ? jamforDagar : 1);
            decimal procJamfor = jamforDagar > 0 && typKapacitetJamfor > 0 ? (decimal)bokadeDygnJamfor / typKapacitetJamfor * 100m : 0m;

            rader.Add(new BelaggningRadDTO
            {
                TypEllerEnhet = grp.Key,
                AntalEnheter = antalITyp,
                TotaltTillgangligaDygn = typKapacitetHuvud,
                BokadeDygn = bokadeDygnHuvud,
                BelaggningProcent = Math.Round(procHuvud, 1),
                JamforelseBokadeDygn = bokadeDygnJamfor,
                JamforelseBelaggningProcent = Math.Round(procJamfor, 1)
            });
        }

        decimal totalProcHuvud = totaltKapacitetDygn > 0 ? (decimal)totaltBokadeDygnHuvud / totaltKapacitetDygn * 100m : 0m;
        int totaltKapacitetJamfor = enheter.Count * (jamforDagar > 0 ? jamforDagar : 1);
        decimal totalProcJamfor = jamforDagar > 0 && totaltKapacitetJamfor > 0 ? (decimal)totaltBokadeDygnJamfor / totaltKapacitetJamfor * 100m : 0m;

        return new BelaggningStatistikDTO
        {
            FranDatum = fran,
            TillDatum = till,
            JamforFranDatum = jamforFran,
            JamforTillDatum = jamforTill,
            TotalKapacitetDygn = totaltKapacitetDygn,
            TotalBokadeDygn = totaltBokadeDygnHuvud,
            TotalBelaggningProcent = Math.Round(totalProcHuvud, 1),
            JamforelseTotalBokadeDygn = totaltBokadeDygnJamfor,
            JamforelseTotalBelaggningProcent = Math.Round(totalProcJamfor, 1),
            Rader = rader.OrderByDescending(r => r.BelaggningProcent).ToList()
        };
    }

    // PB-041 Försäljningsstatistik
    public async Task<ForsaljningStatistikDTO> BeraknaForsaljningAsync(
        DateTime fran, DateTime till, string? valdKategori = null,
        DateTime? jamforFran = null, DateTime? jamforTill = null)
    {
        using var db = await _contextFactory.CreateDbContextAsync();
        await KravStatistikbehorighetAsync(db);

        var radQueryHuvud = db.Bokningsrads.Include(r => r.Bokning)
            .Where(r => r.Status == "AKTIV" && r.Bokning.Bokningsstatus != "AVBOKAD" &&
                        r.PrisRegistreratDatum >= fran && r.PrisRegistreratDatum <= till);

        if (!string.IsNullOrWhiteSpace(valdKategori) && valdKategori != "ALLA")
            radQueryHuvud = radQueryHuvud.Where(r => r.Radtyp == valdKategori);

        var raderHuvud = await radQueryHuvud.ToListAsync();

        List<EntitetsLager.Database.Bokningsrad> raderJamfor = new();
        if (jamforFran.HasValue && jamforTill.HasValue)
        {
            var radQueryJamfor = db.Bokningsrads.Include(r => r.Bokning)
                .Where(r => r.Status == "AKTIV" && r.Bokning.Bokningsstatus != "AVBOKAD" &&
                            r.PrisRegistreratDatum >= jamforFran.Value && r.PrisRegistreratDatum <= jamforTill.Value);

            if (!string.IsNullOrWhiteSpace(valdKategori) && valdKategori != "ALLA")
                radQueryJamfor = radQueryJamfor.Where(r => r.Radtyp == valdKategori);

            raderJamfor = await radQueryJamfor.ToListAsync();
        }

        var kallaKategorier = new[] { "BOENDE", "UTRUSTNING", "SKIDSKOLA", "KONFERENS" };
        var allaKategorier = raderHuvud.Select(r => r.Radtyp)
            .Concat(raderJamfor.Select(r => r.Radtyp))
            .Concat(kallaKategorier)
            .Distinct();

        var resultatRader = new List<ForsaljningRadDTO>();

        foreach (var kat in allaKategorier)
        {
            var katRaderHuvud = raderHuvud.Where(r => r.Radtyp == kat).ToList();
            var katRaderJamfor = raderJamfor.Where(r => r.Radtyp == kat).ToList();

            if (!katRaderHuvud.Any() && !katRaderJamfor.Any() && !string.IsNullOrEmpty(valdKategori) && valdKategori != "ALLA" && kat != valdKategori)
                continue;

            decimal bruttoInklMoms = katRaderHuvud.Sum(r => (r.Radbelopp ?? (r.Antal * r.Enhetspris - r.RabattBelopp)));
            decimal momsBelopp = katRaderHuvud.Sum(r => (r.Radbelopp ?? (r.Antal * r.Enhetspris - r.RabattBelopp)) * (r.MomsProcent / (100m + r.MomsProcent)));
            decimal exklMoms = bruttoInklMoms - momsBelopp;
            decimal jamforBruttoInklMoms = katRaderJamfor.Sum(r => (r.Radbelopp ?? (r.Antal * r.Enhetspris - r.RabattBelopp)));

            resultatRader.Add(new ForsaljningRadDTO
            {
                Kategori = ÖversättKategori(kat),
                AntalBokadePoster = katRaderHuvud.Count,
                SummaExklMoms = Math.Round(exklMoms, 2),
                SummaMoms = Math.Round(momsBelopp, 2),
                SummaInklMoms = Math.Round(bruttoInklMoms, 2),
                JamforelseSummaInklMoms = Math.Round(jamforBruttoInklMoms, 2)
            });
        }

        decimal totaltHuvud = resultatRader.Sum(r => r.SummaInklMoms);
        decimal totaltMoms = resultatRader.Sum(r => r.SummaMoms);
        decimal totaltJamfor = resultatRader.Sum(r => r.JamforelseSummaInklMoms);

        return new ForsaljningStatistikDTO
        {
            FranDatum = fran,
            TillDatum = till,
            TotalForsaljningInklMoms = totaltHuvud,
            TotalMoms = totaltMoms,
            JamforelseTotalForsaljningInklMoms = totaltJamfor,
            Rader = resultatRader.OrderByDescending(r => r.SummaInklMoms).ToList()
        };
    }

    // PB-042 Utrustningsstatistik
    public async Task<UtrustningStatistikDTO> BeraknaUtrustningAsync(
        DateTime fran, DateTime till, DateTime? jamforFran = null, DateTime? jamforTill = null)
    {
        using var db = await _contextFactory.CreateDbContextAsync();
        await KravStatistikbehorighetAsync(db);

        var qHuvud = db.Bokningsrads
            .Include(r => r.Bokning)
            .Include(r => r.Artikel)
            .Where(r => r.Radtyp == "UTRUSTNING" && r.Status == "AKTIV" &&
                        r.Bokning.Bokningsstatus != "AVBOKAD" &&
                        r.PrisRegistreratDatum >= fran && r.PrisRegistreratDatum <= till);

        var raderHuvud = await qHuvud.ToListAsync();

        List<EntitetsLager.Database.Bokningsrad> raderJamfor = new();
        if (jamforFran.HasValue && jamforTill.HasValue)
        {
            var qJamfor = db.Bokningsrads
                .Include(r => r.Bokning)
                .Include(r => r.Artikel)
                .Where(r => r.Radtyp == "UTRUSTNING" && r.Status == "AKTIV" &&
                            r.Bokning.Bokningsstatus != "AVBOKAD" &&
                            r.PrisRegistreratDatum >= jamforFran.Value && r.PrisRegistreratDatum <= jamforTill.Value);
            raderJamfor = await qJamfor.ToListAsync();
        }

        var allaArtiklar = raderHuvud.Select(r => r.Artikel?.Benamning ?? "Övrig Utrustning")
            .Concat(raderJamfor.Select(r => r.Artikel?.Benamning ?? "Övrig Utrustning"))
            .Distinct();

        var resultRader = new List<UtrustningRadDTO>();

        foreach (var art in allaArtiklar)
        {
            var hList = raderHuvud.Where(r => (r.Artikel?.Benamning ?? "Övrig Utrustning") == art).ToList();
            var jList = raderJamfor.Where(r => (r.Artikel?.Benamning ?? "Övrig Utrustning") == art).ToList();

            decimal sumHuvud = hList.Sum(r => r.Radbelopp ?? (r.Antal * r.Enhetspris - r.RabattBelopp));
            int antalHuvud = hList.Count;
            int hyresdagarHuvud = (int)hList.Sum(r => r.Antal);

            decimal sumJamfor = jList.Sum(r => r.Radbelopp ?? (r.Antal * r.Enhetspris - r.RabattBelopp));
            int antalJamfor = jList.Count;

            resultRader.Add(new UtrustningRadDTO
            {
                ArtikelEllerKategori = art,
                AntalUthyrdaEnheter = antalHuvud,
                AntalHyresdagar = hyresdagarHuvud,
                IntaktInklMoms = Math.Round(sumHuvud, 2),
                JamforelseAntalUthyrda = antalJamfor,
                JamforelseIntaktInklMoms = Math.Round(sumJamfor, 2)
            });
        }

        return new UtrustningStatistikDTO
        {
            TotalAntalUthyrningar = resultRader.Sum(r => r.AntalUthyrdaEnheter),
            TotalIntaktInklMoms = resultRader.Sum(r => r.IntaktInklMoms),
            JamforelseTotalIntaktInklMoms = resultRader.Sum(r => r.JamforelseIntaktInklMoms),
            Rader = resultRader.OrderByDescending(r => r.IntaktInklMoms).ToList()
        };
    }

    // PB-043 Skidskolestatistik
    public async Task<SkidskoleStatistikDTO> BeraknaSkidskolaAsync(
        DateTime fran, DateTime till, DateTime? jamforFran = null, DateTime? jamforTill = null)
    {
        using var db = await _contextFactory.CreateDbContextAsync();
        await KravStatistikbehorighetAsync(db);

        var qHuvud = db.Skidskoledeltagandes
            .Include(d => d.Skidskoletillfalle)
            .Include(d => d.Bokningsrad)
                .ThenInclude(r => r.Bokning)
            .Where(d => d.Status != "AVBOKAD" &&
                        d.Bokningsrad.Status != "AVBOKAD" &&
                        d.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD" &&
                        d.Skidskoletillfalle.StartDatumTid >= fran &&
                        d.Skidskoletillfalle.StartDatumTid <= till);

        var deltagareHuvud = await qHuvud.ToListAsync();

        List<EntitetsLager.Database.Skidskoledeltagande> deltagareJamfor = new();
        if (jamforFran.HasValue && jamforTill.HasValue)
        {
            var qJamfor = db.Skidskoledeltagandes
                .Include(d => d.Skidskoletillfalle)
                .Include(d => d.Bokningsrad)
                    .ThenInclude(r => r.Bokning)
                .Where(d => d.Status != "AVBOKAD" &&
                            d.Bokningsrad.Status != "AVBOKAD" &&
                            d.Bokningsrad.Bokning.Bokningsstatus != "AVBOKAD" &&
                            d.Skidskoletillfalle.StartDatumTid >= jamforFran.Value &&
                            d.Skidskoletillfalle.StartDatumTid <= jamforTill.Value);
            deltagareJamfor = await qJamfor.ToListAsync();
        }

        var allaNivar = new[] { "GRON", "BLA", "ROD", "SVART", "PRIVAT" };
        var resultRader = new List<SkidskoleRadDTO>();

        foreach (var niva in allaNivar)
        {
            var hList = deltagareHuvud.Where(d => d.Skidskoletillfalle.Niva == niva || (niva == "PRIVAT" && d.Skidskoletillfalle.Typ == "PRIVAT")).ToList();
            var jList = deltagareJamfor.Where(d => d.Skidskoletillfalle.Niva == niva || (niva == "PRIVAT" && d.Skidskoletillfalle.Typ == "PRIVAT")).ToList();

            int tillfallen = hList.Select(d => d.SkidskoletillfalleID).Distinct().Count();
            int deltagare = hList.Count;
            decimal intakt = hList.Sum(d => d.Bokningsrad.Radbelopp ?? (d.Bokningsrad.Antal * d.Bokningsrad.Enhetspris - d.Bokningsrad.RabattBelopp));

            int jDeltagare = jList.Count;
            decimal jIntakt = jList.Sum(d => d.Bokningsrad.Radbelopp ?? (d.Bokningsrad.Antal * d.Bokningsrad.Enhetspris - d.Bokningsrad.RabattBelopp));

            resultRader.Add(new SkidskoleRadDTO
            {
                NivaEllerTyp = ÖversättNiva(niva),
                Lektionstyp = niva == "PRIVAT" ? "Privat" : "Grupp",
                AntalTillfallen = tillfallen,
                AntalDeltagare = deltagare,
                IntaktInklMoms = Math.Round(intakt, 2),
                JamforelseAntalDeltagare = jDeltagare,
                JamforelseIntaktInklMoms = Math.Round(jIntakt, 2)
            });
        }

        return new SkidskoleStatistikDTO
        {
            TotalAntalDeltagare = resultRader.Sum(r => r.AntalDeltagare),
            TotalAntalTillfallen = deltagareHuvud.Select(d => d.SkidskoletillfalleID).Distinct().Count(),
            TotalIntaktInklMoms = resultRader.Sum(r => r.IntaktInklMoms),
            JamforelseTotalIntaktInklMoms = resultRader.Sum(r => r.JamforelseIntaktInklMoms),
            Rader = resultRader.OrderByDescending(r => r.IntaktInklMoms).ToList()
        };
    }

    private string ÖversättKategori(string kod) => kod?.ToUpper() switch
    {
        "BOENDE" => "Logi & Boende",
        "UTRUSTNING" => "Skid- & Utrustningshyra",
        "SKIDSKOLA" => "Skidskola & Privatlektioner",
        "KONFERENS" => "Konferenslokaler",
        _ => kod ?? "Övrigt"
    };

    private string ÖversättNiva(string niva) => niva?.ToUpper() switch
    {
        "GRON" => "Grön (Nybörjare)",
        "BLA" => "Blå (Medel)",
        "ROD" => "Röd (Avancerad)",
        "SVART" => "Svart (Expert)",
        "PRIVAT" => "Privatlektioner",
        _ => niva ?? "Övrigt"
    };
}