using DataLager;
using Microsoft.EntityFrameworkCore;
using SkiCenter.DemoData;

// SkiCenter.DemoData: skapar om den lokala demodatabasen med påhittad data.
//
//   dotnet run --project Verktyg/SkiCenter.DemoData -- skript
//       Skriver ut det CREATE-skript som EnsureCreated använder.
//       Ansluter inte till någon databas.
//
//   dotnet run --project Verktyg/SkiCenter.DemoData -- aterstall
//       Raderar och skapar om (localdb)\MSSQLLocalDB / SkiCenterDemo efter
//       bekräftelse, kontrollerar index och fyller databasen med demodata.
//
// Ordning: spärr -> (bekräftelse) -> först därefter databasåtkomst.

const int Ok = 0;
const int Avbrutet = 1;
const int Sparrad = 2;
const int Fel = 3;

string lage = args.Length == 1 ? args[0].Trim().ToLowerInvariant() : string.Empty;

if (lage != "skript" && lage != "aterstall")
{
    Console.WriteLine("Användning: dotnet run --project Verktyg/SkiCenter.DemoData -- <skript|aterstall>");
    return Avbrutet;
}

string anslutningsstrang;
try
{
    // Spärr 1: målet byggs från konstanter och kontrolleras före allt annat.
    anslutningsstrang = Malsparr.SkapaAnslutningsstrang();
}
catch (MalsparrException ex)
{
    Console.Error.WriteLine(ex.Message);
    return Sparrad;
}

// I läget skript blir raden en SQL-kommentar så att utdatan förblir giltig SQL.
string malrad = $"Mål: {Malsparr.Server} / {Malsparr.Databas} (Windows-inloggning)";
Console.WriteLine(lage == "skript" ? "-- " + malrad : malrad);

// Spärr 2: radering kräver uttrycklig bekräftelse innan någon anslutning görs.
if (lage == "aterstall" && !BekraftaRadering())
{
    Console.WriteLine("Avbrutet. Ingenting har ändrats och ingen anslutning har gjorts.");
    return Avbrutet;
}

var options = new DbContextOptionsBuilder<SkiCenterDbContext>()
    .UseSqlServer(anslutningsstrang)
    .Options;

try
{
    await using var context = new SkiCenterDbContext(options);

    // Spärr 3: kontrollera den anslutningssträng som kontexten faktiskt fick.
    Malsparr.Kontrollera(context.Database.GetConnectionString());

    if (lage == "skript")
    {
        // GenerateCreateScript bygger skriptet från EF-modellen utan att ansluta.
        Console.WriteLine(context.Database.GenerateCreateScript());
        return Ok;
    }

    Console.WriteLine("Raderar databasen om den finns...");
    await context.Database.EnsureDeletedAsync();

    Console.WriteLine("Skapar databasen från EF-modellen (EnsureCreated)...");
    await context.Database.EnsureCreatedAsync();

    bool schemaOk = await SchemaKontroll.KontrolleraAsync(context);

    Console.WriteLine("Fyller databasen med demodata...");
    await new DemoDataSkapare(context).FyllAsync();

    Console.WriteLine();
    Console.WriteLine("Klart. Demokonton (endast lokal demodatabas):");
    foreach (var (anvandarnamn, roll, aktiv) in DemoDataSkapare.Demokonton)
        Console.WriteLine($"  {anvandarnamn,-18} {roll,-14} {(aktiv ? "" : "(inaktivt)")}");
    Console.WriteLine($"  Lösenord för alla demokonton: {DemoDataSkapare.DemoLosenord}");

    return schemaOk ? Ok : Fel;
}
catch (MalsparrException ex)
{
    Console.Error.WriteLine(ex.Message);
    return Sparrad;
}
catch (Exception ex)
{
    Console.Error.WriteLine("Fel: " + ex.Message);
    return Fel;
}

static bool BekraftaRadering()
{
    if (Console.IsInputRedirected)
    {
        Console.Error.WriteLine("Bekräftelse krävs och kan inte ges via omdirigerad indata.");
        return false;
    }

    Console.WriteLine();
    Console.WriteLine($"VARNING: Databasen {Malsparr.Databas} på {Malsparr.Server} raderas och skapas om.");
    Console.WriteLine("All data i den databasen försvinner.");
    Console.Write($"Skriv {Malsparr.Databas} för att fortsätta, eller tryck Enter för att avbryta: ");

    string? svar = Console.ReadLine();
    return string.Equals(svar, Malsparr.Databas, StringComparison.Ordinal);
}
