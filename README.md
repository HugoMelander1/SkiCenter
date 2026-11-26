# SkiCenter – Bokningssystem

SkiCenter är ett internt system för personalen på en skidanläggning. Det hanterar kunder, boendebokningar med in- och utcheckning, uthyrning av utrustning, skidskola, betalningar, faktureringsunderlag och statistik. Vad man kan göra styrs av vilken roll man har. Systemet började som ett grupparbete i skolan, och jag arbetar nu vidare med det på egen hand.

**Teknik:** C#, .NET 8, WPF, MVVM (CommunityToolkit.Mvvm), Entity Framework Core och SQL Server.

## Struktur

Lösningen är uppdelad i lager. Varje lager använder bara lagren under sig.

| Mapp | Ansvar |
|---|---|
| `PresentationsLager` | Själva programmet: fönster och vyer i XAML, ViewModels och det gemensamma utseendet. Här startar appen. |
| `AffärsLager` | Det mesta av verksamhetslogiken, till exempel priser, rabatter, behörigheter och vad som får bokas. ViewModels anropar tjänsterna här. |
| `DataLager` | Kopplingen till databasen via Entity Framework (`SkiCenterDbContext`) och några repositories. |
| `EntitetsLager` | Klasserna som motsvarar databasens tabeller. |
| `Verktyg/SkiCenter.DemoData` | Ett separat verktyg som skapar en lokal demodatabas med påhittad data. Det ingår inte i appen. |
| `docs` | En checklista för att testa systemet för hand, roll för roll. |

## Köra med demodatabasen

Du behöver .NET 8 SDK och SQL Server LocalDB, som följer med Visual Studio.

1. Skapa demodatabasen. Verktyget frågar om bekräftelse innan det raderar något och fungerar bara mot `(localdb)\MSSQLLocalDB` och databasen `SkiCenterDemo`:
   ```powershell
   dotnet run --project Verktyg/SkiCenter.DemoData -- aterstall
   ```
2. Peka appen mot demodatabasen. Anslutningen sparas i User Secrets och aldrig i repot:
   ```powershell
   dotnet user-secrets set "ConnectionStrings:SkiCenter" "Server=(localdb)\MSSQLLocalDB;Database=SkiCenterDemo;Trusted_Connection=True;TrustServerCertificate=True" --project .\PresentationsLager\PresentationsLager.csproj
   ```
3. Starta appen:
   ```powershell
   dotnet run --project PresentationsLager/PresentationsLager.csproj
   ```

Demokontona och vad du kan testa med dem finns i [docs/testchecklista.md](docs/testchecklista.md). Datumen i demodatan räknas från den dag databasen skapas.
