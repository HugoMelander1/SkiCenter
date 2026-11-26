using DataLager;
using EntitetsLager.Database;
using Microsoft.AspNetCore.Identity;

namespace SkiCenter.DemoData;

// Skapar påhittad, deterministisk demodata. Datum räknas relativt dagens datum
// så att incheckning, utcheckning och skidskola går att testa samma dag som
// databasen återställs.
//
// Värden som koder, statusar och kundnummerformat följer det appens kod
// själv skapar eller söker efter. Inga riktiga personer, företag eller adresser:
// e-post på example.com, organisationsnummer och telefonnummer med nollor.
internal sealed class DemoDataSkapare
{
    public const string DemoLosenord = "Demo1234!";

    public static readonly (string Anvandarnamn, string Roll, bool Aktiv)[] Demokonton =
    {
        ("demo.master", "Master", true),
        ("demo.reception", "Reception", true),
        ("demo.skidshop", "Skidshop", true),
        ("demo.ekonomi", "Ekonomi", true),
        ("demo.marknad", "Marknadschef", true),
        ("demo.admin", "Administratör", true),
        ("demo.inaktiv", "Reception", false)
    };

    private const decimal Avbestallningsskydd = 300m; // Samma fasta belopp som appen använder.

    private readonly SkiCenterDbContext _context;
    private readonly PasswordHasher<Anvandare> _hasher = new();
    private readonly DateTime _idag = DateTime.Today;
    private readonly DateTime _nuUtc = DateTime.UtcNow;
    private readonly DateOnly _prisStart;

    // Poster som ska vara inaktiva. Aktiv har databasstandardvärdet true i modellen,
    // så EF skickar inte false vid INSERT. De inaktiveras därför i ett andra steg.
    private readonly List<Action> _inaktiveringar = new();

    private readonly Dictionary<string, Anvandare> _anvandare = new();
    private readonly Dictionary<string, Artikel> _artiklar = new();
    private readonly Dictionary<string, Boendeenhet> _enheter = new();
    private readonly List<Kund> _kunder = new();

    public DemoDataSkapare(SkiCenterDbContext context)
    {
        _context = context;
        _prisStart = DateOnly.FromDateTime(_idag.AddYears(-1));
    }

    public async Task FyllAsync()
    {
        SkapaRollerOchAnvandare();
        SkapaBoende();
        SkapaUtrustning();
        SkapaSkidskola();
        SkapaKunder();
        SkapaBoendebokningar();

        await _context.SaveChangesAsync();

        foreach (var inaktivera in _inaktiveringar)
            inaktivera();

        await _context.SaveChangesAsync();
    }

    private void SkapaRollerOchAnvandare()
    {
        var roller = new Dictionary<string, Roll>
        {
            ["Master"] = new() { Namn = "Master", HarFullAtkomst = true, Beskrivning = "Full åtkomst (demo)." },
            ["Reception"] = new() { Namn = "Reception", Beskrivning = "Kunder, bokningar och reception (demo)." },
            ["Skidshop"] = new() { Namn = "Skidshop", Beskrivning = "Utrustning och skidskola (demo)." },
            ["Ekonomi"] = new() { Namn = "Ekonomi", Beskrivning = "Betalningar, fakturering och statistik (demo)." },
            ["Marknadschef"] = new() { Namn = "Marknadschef", Beskrivning = "Företagsvillkor och statistik (demo)." },
            ["Administratör"] = new() { Namn = "Administratör", Beskrivning = "Grunddata och konton (demo)." }
        };

        _context.Rolls.AddRange(roller.Values);

        foreach (var (anvandarnamn, roll, aktiv) in Demokonton)
        {
            var anvandare = new Anvandare
            {
                Anvandarnamn = anvandarnamn,
                Namn = "Demo " + roll + (aktiv ? "" : " (inaktiv)"),
                Roll = roller[roll],
                Aktiv = true,
                SkapadDatum = _nuUtc
            };
            anvandare.LosenordHash = _hasher.HashPassword(anvandare, DemoLosenord);

            _context.Anvandares.Add(anvandare);
            _anvandare[anvandarnamn] = anvandare;

            if (!aktiv)
                _inaktiveringar.Add(() => anvandare.Aktiv = false);
        }
    }

    private Artikel SkapaArtikel(string kod, string benamning, string kategori, decimal moms)
    {
        var artikel = new Artikel
        {
            Artikelkod = kod,
            Benamning = benamning,
            Kategori = kategori,
            MomsProcent = moms,
            Aktiv = true
        };

        _context.Artikels.Add(artikel);
        _artiklar[kod] = artikel;
        return artikel;
    }

    private void LaggTillPris(
        Artikel artikel,
        decimal belopp,
        string prisenhet,
        string? periodkod = null,
        int? minAntal = null,
        int? maxAntal = null,
        string? beskrivning = null)
    {
        artikel.Prisregels.Add(new Prisregel
        {
            Belopp = belopp,
            Prisenhet = prisenhet,
            Periodkod = periodkod,
            MinAntal = minAntal,
            MaxAntal = maxAntal,
            GiltigFran = _prisStart,
            Beskrivning = beskrivning,
            Aktiv = true
        });
    }

    private void SkapaBoende()
    {
        // Moms och priser är demovärden.
        (string Kod, string Namn, int Kapacitet, decimal Yta, decimal Pris, string Prefix, int Antal)[] typer =
        {
            ("LOGI_STUGA4", "Stuga 4 bäddar", 4, 45m, 1200m, "S", 4),
            ("LOGI_LGH6", "Lägenhet 6 bäddar", 6, 70m, 1800m, "L", 3),
            ("LOGI_RUM2", "Dubbelrum", 2, 20m, 850m, "R", 4)
        };

        foreach (var typ in typer)
        {
            var artikel = SkapaArtikel(typ.Kod, typ.Namn, "BOENDE", 12m);
            LaggTillPris(artikel, typ.Pris, "NATT", beskrivning: "Demopris per natt");

            var boendetyp = new Boendetyp
            {
                Artikel = artikel,
                Namn = typ.Namn,
                Kapacitet = typ.Kapacitet,
                YtaKvadratmeter = typ.Yta,
                Beskrivning = "Påhittad boendetyp för demo.",
                Aktiv = true
            };

            for (int i = 1; i <= typ.Antal; i++)
            {
                var enhet = new Boendeenhet
                {
                    Enhetskod = $"{typ.Prefix}{i:D2}",
                    Status = "TILLGANGLIG",
                    Aktiv = true
                };
                boendetyp.Boendeenhets.Add(enhet);
                _enheter[enhet.Enhetskod] = enhet;
            }

            _context.Boendetyps.Add(boendetyp);
        }
    }

    private void SkapaUtrustning()
    {
        // Appen söker paketpris med Prisenhet PAKET, Periodkod ANTAL_DAGAR
        // och MinAntal = MaxAntal = antal dagar.
        (string Kod, string Namn, string Kategori, decimal Forsta, decimal Extra, string Prefix, int Antal)[] typer =
        {
            ("UTR_ALPIN", "Alpinpaket", "ALPIN", 300m, 200m, "ALP", 6),
            ("UTR_SNOWBOARD", "Snowboardpaket", "SNOWBOARD", 320m, 210m, "SNB", 4),
            ("UTR_SKOTER", "Snöskoter", "SKOTER", 1500m, 1500m, "SKO", 2)
        };

        foreach (var typ in typer)
        {
            var artikel = SkapaArtikel(typ.Kod, typ.Namn, "UTRUSTNING", 25m);

            for (int dagar = 1; dagar <= 7; dagar++)
            {
                LaggTillPris(
                    artikel,
                    typ.Forsta + typ.Extra * (dagar - 1),
                    "PAKET",
                    "ANTAL_DAGAR",
                    dagar,
                    dagar,
                    $"Demopaket {dagar} dagar");
            }

            var utrustningstyp = new Utrustningstyp
            {
                Artikel = artikel,
                Namn = typ.Namn,
                Kategori = typ.Kategori,
                Aktiv = true
            };

            for (int i = 1; i <= typ.Antal; i++)
            {
                bool trasig = typ.Prefix == "ALP" && i == typ.Antal;

                utrustningstyp.Utrustningsenhets.Add(new Utrustningsenhet
                {
                    Inventarienummer = $"{typ.Prefix}-{i:D3}",
                    LangdCm = typ.Prefix == "SKO" ? null : (short)(145 + i * 5),
                    Storlek = typ.Prefix == "SKO" ? null : $"{38 + i}",
                    Status = trasig ? "TRASIG" : "TILLGANGLIG",
                    Aktiv = true
                });
            }

            _context.Utrustningstyps.Add(utrustningstyp);
        }
    }

    private void SkapaSkidskola()
    {
        // Gruppkurser: artikelkod SKID_<nivå>, prisenhet PERSON.
        foreach (var (niva, namn) in new[] { ("GRON", "Grön"), ("BLA", "Blå"), ("ROD", "Röd"), ("SVART", "Svart") })
        {
            var artikel = SkapaArtikel("SKID_" + niva, $"Skidskola grupp {namn}", "SKIDSKOLA", 6m);
            LaggTillPris(artikel, 450m, "PERSON", beskrivning: "Demopris per person och pass");
        }

        // Privatlektion: exakt en prisregel ska matcha antalet personer (1 eller 2).
        var privat = SkapaArtikel("SKID_PRIVAT", "Privatlektion", "SKIDSKOLA", 6m);
        LaggTillPris(privat, 950m, "PERSON", minAntal: 1, maxAntal: 1, beskrivning: "Demopris en person");
        LaggTillPris(privat, 1500m, "PERSON", minAntal: 2, maxAntal: 2, beskrivning: "Demopris två personer");

        var larare = new[]
        {
            new Skidlarare { Namn = "Demolärare Ada", Epost = "ada.larare@example.com", Telefonnummer = "000-000 10 01", Aktiv = true },
            new Skidlarare { Namn = "Demolärare Bo", Epost = "bo.larare@example.com", Telefonnummer = "000-000 10 02", Aktiv = true },
            new Skidlarare { Namn = "Demolärare Cia", Epost = "cia.larare@example.com", Telefonnummer = "000-000 10 03", Aktiv = true },
            new Skidlarare { Namn = "Demolärare Dan (inaktiv)", Epost = "dan.larare@example.com", Telefonnummer = "000-000 10 04", Aktiv = true }
        };
        _context.Skidlarares.AddRange(larare);
        _inaktiveringar.Add(() => larare[3].Aktiv = false);

        // Framtida grupptillfällen enligt appens pass: FM 08–12, EM 13–17.
        void Grupp(int dagarFram, bool fm, string niva, Skidlarare skidlarare)
        {
            DateTime start = _idag.AddDays(dagarFram).AddHours(fm ? 8 : 13);
            _context.Skidskoletillfalles.Add(new Skidskoletillfalle
            {
                Skidlarare = skidlarare,
                Artikel = _artiklar["SKID_" + niva],
                StartDatumTid = start,
                SlutDatumTid = start.AddHours(4),
                Typ = "GRUPP",
                Niva = niva,
                MaxDeltagare = 10,
                Status = "PLANERAD"
            });
        }

        Grupp(1, true, "GRON", larare[0]);
        Grupp(1, true, "BLA", larare[1]);
        Grupp(2, false, "ROD", larare[2]);
        Grupp(3, true, "SVART", larare[0]);
    }

    private void SkapaKunder()
    {
        // Appen numrerar kunder som prefix + (10001 + antal kunder).
        // Demodatan följer samma löpande serie så att nästa kund får ett ledigt nummer.
        string[] privatkunder =
        {
            "Alva Demo", "Erik Exempel", "Sara Testsson", "Johan Provsson",
            "Maja Fiktiv", "Olle Påhittad", "Lisa Låtsas", "Nils Demosson"
        };

        int lopnummer = 0;

        foreach (string namn in privatkunder)
        {
            lopnummer++;
            string[] delar = namn.Split(' ');
            var kund = NyKund("P", lopnummer);
            kund.Privatkund = new Privatkund
            {
                Fornamn = delar[0],
                Efternamn = delar[1],
                Kreditgrans = 12000m
            };
        }

        (string Namn, string Kontakt)[] foretag =
        {
            ("Demo Bygg AB", "Kim Kontakt"),
            ("Exempel Konsult AB", "Robin Referens")
        };

        for (int i = 0; i < foretag.Length; i++)
        {
            lopnummer++;
            var kund = NyKund("F", lopnummer);
            kund.Foretagskund = new Foretagskund
            {
                Foretagsnamn = foretag[i].Namn,
                Organisationsnummer = $"000000-{i + 1:D4}",
                Kontaktperson = foretag[i].Kontakt,
                Kundstatus = "EJ_GODKAND"
            };
        }

        // Ett aktivt avtal för det första företaget (endast en giltig rabatt per kund).
        _kunder[8].Kundrabatts.Add(new Kundrabatt
        {
            RabattProcent = 10m,
            RabattTyp = "Företagsavtal",
            GiltigFran = _prisStart,
            Orsak = "Demoavtal",
            GodkandAvAnvandare = _anvandare["demo.marknad"],
            SkapadDatum = _nuUtc,
            Aktiv = true
        });
    }

    private Kund NyKund(string kundtyp, int lopnummer)
    {
        var kund = new Kund
        {
            Kundnummer = $"{kundtyp}{10000 + lopnummer}",
            Kundtyp = kundtyp,
            Adress = $"Demovägen {lopnummer}",
            Postnummer = $"000 {lopnummer:D2}",
            Ort = "Demostad",
            Telefonnummer = $"000-000 00 {lopnummer:D2}",
            Epost = $"kund{lopnummer:D2}@example.com",
            Kommentar = "Påhittad demokund.",
            SkapadDatum = _nuUtc.AddDays(-120),
            Aktiv = true
        };

        _context.Kunds.Add(kund);
        _kunder.Add(kund);
        return kund;
    }

    private enum Lage
    {
        Utcheckad,          // Avslutad vistelse, betald, rummet städat.
        Reserverad,         // Ej incheckad.
        IncheckadBetald,    // Kan checkas ut.
        IncheckadObetald    // Utcheckning ska stoppas.
    }

    private void SkapaBoendebokningar()
    {
        // Bokningsnumren är löpande från B0001, i linje med appens nummerserie.
        int nummer = 0;

        void Boka(int kundIndex, string enhetskod, int franDag, int tillDag, bool skydd, int gaster, Lage lage)
            => SkapaBoendebokning(++nummer, _kunder[kundIndex], enhetskod, franDag, tillDag, skydd, gaster, lage);

        // Historik för statistik och kundhistorik.
        Boka(0, "S01", -60, -56, false, 3, Lage.Utcheckad);
        Boka(1, "L01", -30, -25, true, 5, Lage.Utcheckad);
        Boka(8, "S02", -14, -10, false, 4, Lage.Utcheckad);

        // Reception i dag.
        Boka(2, "S03", 0, 3, false, 2, Lage.Reserverad);          // Ankommer i dag: incheckning.
        Boka(3, "R01", -2, 1, false, 2, Lage.IncheckadBetald);    // Avreser i morgon: utcheckning lyckas.
        Boka(4, "R02", -1, 2, false, 2, Lage.IncheckadObetald);   // Utcheckning stoppas av betalningskontrollen.

        // Framtida bokningar för ombokning och avbokning.
        Boka(5, "L02", 14, 18, true, 4, Lage.Reserverad);
        Boka(9, "S04", 30, 35, false, 4, Lage.Reserverad);
    }

    private void SkapaBoendebokning(
        int nummer,
        Kund kund,
        string enhetskod,
        int franDag,
        int tillDag,
        bool skydd,
        int gaster,
        Lage lage)
    {
        var enhet = _enheter[enhetskod];
        var boendetyp = _context.Boendetyps.Local.Single(t => t.Boendeenhets.Contains(enhet));
        var artikel = boendetyp.Artikel;
        var prisregel = artikel.Prisregels.Single();

        DateTime fran = _idag.AddDays(franDag);
        DateTime till = _idag.AddDays(tillDag);
        int natter = tillDag - franDag;

        decimal rabattProcent = kund.Kundrabatts.FirstOrDefault()?.RabattProcent ?? 0m;
        decimal brutto = prisregel.Belopp * natter;
        decimal rabatt = decimal.Round(brutto * rabattProcent / 100m, 2, MidpointRounding.AwayFromZero);
        decimal total = brutto - rabatt + (skydd ? Avbestallningsskydd : 0m);

        DateTime skapadUtc = (franDag > 0 ? _nuUtc : fran.ToUniversalTime()).AddDays(-20);
        var reception = _anvandare["demo.reception"];

        var reservation = new Boendereservation
        {
            Boendeenhet = enhet,
            FranDatumTid = fran,
            TillDatumTid = till,
            AntalGaster = gaster,
            Status = lage switch
            {
                Lage.Utcheckad => "UTCHECKAD",
                Lage.Reserverad => "RESERVERAD",
                _ => "INCHECKAD"
            }
        };

        if (lage != Lage.Reserverad)
            reservation.IncheckningsDatumTid = fran.AddHours(15);

        if (lage == Lage.Utcheckad)
        {
            reservation.UtcheckningsDatumTid = till.AddHours(10);
            reservation.StadadDatumTid = till.AddHours(13);
        }

        var bokning = new Bokning
        {
            Bokningsnummer = $"B{nummer:D4}",
            Kund = kund,
            SkapadAvAnvandare = reception,
            SkapadDatum = skapadUtc,
            SenastAndradDatum = skapadUtc,
            Bokningsstatus = "BEKRAFTAD",
            Avbestallningsskydd = skydd,
            Kommentar = "Påhittad demobokning.",
            Betalningsplan = new Betalningsplan
            {
                Totalbelopp = total,
                SkapadDatum = skapadUtc,
                Status = "AKTIV"
            }
        };

        bokning.Bokningsrads.Add(new Bokningsrad
        {
            Artikel = artikel,
            Prisregel = prisregel,
            Radtyp = "BOENDE",
            Beskrivning = $"{boendetyp.Namn} ({enhet.Enhetskod}) - {natter} nätter",
            Antal = natter,
            Enhetspris = prisregel.Belopp,
            MomsProcent = artikel.MomsProcent,
            RabattProcent = rabattProcent,
            RabattBelopp = rabatt,
            PrisRegistreratDatum = skapadUtc,
            Status = "AKTIV",
            Boendereservation = reservation
        });

        bool betald = lage is Lage.Utcheckad or Lage.IncheckadBetald;
        bool vantande = lage == Lage.IncheckadObetald;

        if (betald || vantande)
        {
            var post = new Betalningspost
            {
                Typ = "FULLBETALNING",
                Belopp = total,
                Forfallodatum = DateOnly.FromDateTime(fran),
                Status = betald ? "BETALD" : "VANTAR",
                BetaldDatum = betald ? fran.ToUniversalTime().AddHours(16) : null,
                ExternReferens = betald ? $"DEMO-B{nummer:D4}" : null,
                RegistreradAv = reception,
                Kommentar = "Påhittad demobetalning."
            };

            post.Betalningsstatushistoriks.Add(new Betalningsstatushistorik
            {
                NyStatus = "VANTAR",
                AndradDatum = skapadUtc,
                AndradAvAnvandare = reception,
                Kommentar = "Demopost skapad."
            });

            if (betald)
            {
                post.Betalningsstatushistoriks.Add(new Betalningsstatushistorik
                {
                    TidigareStatus = "VANTAR",
                    NyStatus = "BETALD",
                    AndradDatum = post.BetaldDatum!.Value,
                    AndradAvAnvandare = reception,
                    Kommentar = "Demobetalning registrerad."
                });
            }

            bokning.Betalningsplan!.Betalningsposts.Add(post);
        }

        _context.Boknings.Add(bokning);
    }
}
