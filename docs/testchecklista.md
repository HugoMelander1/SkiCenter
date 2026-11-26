# Testchecklista för manuell regressionstest

Den här checklistan används före och efter varje städsteg för att kontrollera att appens beteende inte har ändrats. Den bygger på demodatan från `Verktyg/SkiCenter.DemoData`.

## Förberedelser

1. Återställ demodatabasen samma dag som du testar. Datumen i demodatan räknas från dagens datum.
   ```powershell
   dotnet run --project Verktyg/SkiCenter.DemoData -- aterstall
   ```
2. Låt appens User Secrets peka på demodatabasen:
   `Server=(localdb)\MSSQLLocalDB;Database=SkiCenterDemo;Trusted_Connection=True;TrustServerCertificate=True`
3. Starta appen:
   ```powershell
   dotnet run --project PresentationsLager/PresentationsLager.csproj
   ```
4. Kör avsnitten i ordning: Allmänt, Reception, Skidshop, Ekonomi, Marknadschef, Administratör och Master. Flera steg bygger på varandra. Återställ databasen före varje ny testomgång.

Markera `[x]` i kolumnen **Före** (före städsteget) och **Efter** (efter städsteget). Skriv avvikelser under *Anteckningar* längst ner.

### Demokonton (endast lokal demodatabas)

Alla demokonton har lösenordet `Demo1234!`.

| Användarnamn | Roll | Startvy |
|---|---|---|
| demo.master | Master | Bokningar |
| demo.reception | Reception | Bokningar |
| demo.skidshop | Skidshop | Utrustning |
| demo.ekonomi | Ekonomi | Fakturering |
| demo.marknad | Marknadschef | Statistik |
| demo.admin | Administratör | Administration |
| demo.inaktiv | Reception (inaktivt) | Ingen, inloggningen nekas |

### Demodata i korthet

Kunder (kundnummer följer appens serie):

| Kundnr | Namn |
|---|---|
| P10001 | Alva Demo |
| P10002 | Erik Exempel |
| P10003 | Sara Testsson |
| P10004 | Johan Provsson |
| P10005 | Maja Fiktiv |
| P10006 | Olle Påhittad |
| P10007 | Lisa Låtsas |
| P10008 | Nils Demosson |
| F10009 | Demo Bygg AB (10 % företagsavtal) |
| F10010 | Exempel Konsult AB |

Boende:

| Typ | Enheter | Pris per natt |
|---|---|---|
| Stuga 4 bäddar | S01–S04 | 1 200 kr |
| Lägenhet 6 bäddar | L01–L03 | 1 800 kr |
| Dubbelrum | R01–R04 | 850 kr |

Utrustning har paketpris för 1–7 dagar:

| Typ | Exemplar | Pris |
|---|---|---|
| Alpinpaket | ALP-001–ALP-006 (ALP-006 är TRASIG) | 300 kr för första dagen, sedan 200 kr per dag |
| Snowboardpaket | SNB-001–SNB-004 | 320 kr för första dagen, sedan 210 kr per dag |
| Snöskoter | SKO-001–SKO-002 | 1 500 kr per dag |

Skidskola:
- Gruppkurser `SKID_GRON`, `SKID_BLA`, `SKID_ROD` och `SKID_SVART` kostar 450 kr per person.
- `SKID_PRIVAT` kostar 950 kr för en person och 1 500 kr för två personer.
- Lärare: Demolärare Ada, Bo och Cia. Demolärare Dan är inaktiv.

Grupptillfällen (D = dagens datum):

| Dag | Pass | Nivå | Lärare |
|---|---|---|---|
| D+1 | FM | Grön | Ada |
| D+1 | FM | Blå | Bo |
| D+2 | EM | Röd | Cia |
| D+3 | FM | Svart | Ada |

Boendebokningar:

| Nr | Kund | Enhet | Period | Läge |
|---|---|---|---|---|
| B0001 | P10001 | S01 | D-60 till D-56 | Utcheckad, betald |
| B0002 | P10002 | L01 | D-30 till D-25 | Utcheckad, betald, med avbeställningsskydd |
| B0003 | F10009 | S02 | D-14 till D-10 | Utcheckad, betald, 10 % rabatt |
| B0004 | P10003 | S03 | D till D+3 | Reserverad, ankommer i dag |
| B0005 | P10004 | R01 | D-2 till D+1 | Incheckad, betald (2 550 kr) |
| B0006 | P10005 | R02 | D-1 till D+2 | Incheckad, obetald (2 550 kr väntar) |
| B0007 | P10006 | L02 | D+14 till D+18 | Reserverad, med avbeställningsskydd |
| B0008 | F10010 | S04 | D+30 till D+35 | Reserverad |

Demodatan innehåller inga uthyrningar, skidskoledeltaganden, faktureringsunderlag eller bekräftelser. Dessa skapas av stegen nedan.

## Allmänt

| ID | Steg | Förväntat resultat | Före | Efter |
|---|---|---|---|---|
| G1 | Starta appen. | Dialogen om databasanslutningen visar 11 artiklar. Därefter öppnas inloggningsfönstret. | [ ] | [ ] |
| G2 | Logga in som `demo.inaktiv`. | Inloggningen nekas med ett meddelande om uppgifter eller aktivt konto. | [ ] | [ ] |
| G3 | Logga in som `demo.reception` med fel lösenord. | Inloggningen nekas. Lösenordsfältet töms. | [ ] | [ ] |
| G4 | Logga in som `demo.reception` och klicka Logga ut. | Huvudfönstret stängs och inloggningsfönstret visas. | [ ] | [ ] |

## Reception (`demo.reception`)

| ID | Steg | Förväntat resultat | Före | Efter |
|---|---|---|---|---|
| R1 | Logga in. | Startvyn är Bokningar. B0001–B0008 visas. | [ ] | [ ] |
| R2 | Kontrollera menyn. | Kunder, Bokningar, Boka boende, Skidskola, Fakturering och Bekräftelser är tillgängliga. Utrustning, Statistik och Administration är inte tillgängliga. | [ ] | [ ] |
| R3 | Välj B0004 (S03), bekräfta att gästen är på plats och checka in. | Incheckningen lyckas och reservationen blir INCHECKAD. | [ ] | [ ] |
| R4 | Välj B0005 (R01) och checka ut. | Utcheckningen lyckas och reservationen blir UTCHECKAD. | [ ] | [ ] |
| R5 | Välj B0006 (R02) och checka ut. | Utcheckningen stoppas: 2 550,00 kr återstår att betala. | [ ] | [ ] |
| R6 | Välj B0005 igen, markera rummet R01 som städat. | Rummet markeras som städat. | [ ] | [ ] |
| R7 | Boka boende för P10001: Dubbelrum R03, D+7 till D+9, utan skydd. | Bokningen skapas med nästa B-nummer (B0009). P10001 har en tidigare utcheckning och får 8 % logirabatt (PB-037): 1 700 − 136 = 1 564 kr. | [ ] | [ ] |
| R7b | Boka boende för P10007 (ingen tidigare vistelse): Dubbelrum R03, D+10 till D+11. | Ingen rabatt: 850 kr. | [ ] | [ ] |
| R8 | Boka boende för F10009: Dubbelrum R04, D+7 till D+8. | Rabatten 10 % visas och dras av: 765 kr. | [ ] | [ ] |
| R9 | Öppna Bekräftelser. | Bokningsbekräftelser för bokningarna i R7, R7b och R8 visas. | [ ] | [ ] |
| R10 | Omboka B0007 till D+20 till D+24 i samma lägenhet. | Ombokningen sparas och en ombokningsbekräftelse skapas. | [ ] | [ ] |
| R11 | Avboka hela B0008. | Bokningen blir AVBOKAD och en avbokningsbekräftelse skapas. | [ ] | [ ] |
| R12 | Kunder: skapa ny privatkund (påhittade uppgifter, e-post på example.com). | Kunden sparas med kundnummer P10011. | [ ] | [ ] |
| R13 | Kunder: öppna P10001 och visa historik. | B0001 och bokningen från R7 visas. | [ ] | [ ] |
| R14 | Skidskola: boka en deltagare för P10002 på Grön D+1 FM. | Bokningen lyckas och lediga platser minskar med 1. | [ ] | [ ] |

## Skidshop (`demo.skidshop`)

| ID | Steg | Förväntat resultat | Före | Efter |
|---|---|---|---|---|
| S1 | Logga in. | Startvyn är Utrustning. | [ ] | [ ] |
| S2 | Kontrollera menyn. | Kunder, Bokningar, Utrustning och Skidskola är tillgängliga. Boka boende, Fakturering, Bekräftelser, Statistik och Administration är inte tillgängliga. | [ ] | [ ] |
| S3 | Sök ledig Alpin-utrustning D till D+2. | ALP-001–ALP-005 visas. ALP-006 (TRASIG) visas inte. | [ ] | [ ] |
| S4 | Skapa ny bokning för P10002 med ALP-001, D till D+2. | Bokningen skapas med ett nytt B-nummer och priset 500 kr. | [ ] | [ ] |
| S5 | Lämna ut ALP-001 från bokningen i S4. | Exemplaret registreras som utlämnat. | [ ] | [ ] |
| S6 | Återlämna ALP-001. | Exemplaret registreras som återlämnat och är ledigt igen. | [ ] | [ ] |
| S7 | Boka SKO-001 för P10003, D till D+1, och försök lämna ut utan att bocka i körkortsrutan. | Utlämningen stoppas: skoterkörkort måste verifieras. | [ ] | [ ] |
| S8 | Bocka i körkortsrutan och lämna ut igen. | Utlämningen lyckas. | [ ] | [ ] |
| S9 | Skidskola: skapa tillfälle D+4, FM, Grön, Demolärare Bo. | Tillfället skapas. | [ ] | [ ] |
| S10 | Skapa samma tillfälle igen med Demolärare Cia. | Stoppas: det finns redan en grupp på nivån under passet. | [ ] | [ ] |
| S11 | Kontrollera lärarlistan. | Demolärare Dan (inaktiv) går inte att välja. | [ ] | [ ] |
| S12 | Privatlektion: boka två deltagare för P10004, D+2 EM, Demolärare Ada. | Bokningen lyckas med priset för två personer. | [ ] | [ ] |

## Ekonomi (`demo.ekonomi`)

| ID | Steg | Förväntat resultat | Före | Efter |
|---|---|---|---|---|
| E1 | Logga in. | Startvyn är Fakturering. | [ ] | [ ] |
| E2 | Kontrollera menyn. | Kunder, Bokningar, Fakturering och Statistik är tillgängliga. Boka boende, Utrustning, Skidskola, Bekräftelser och Administration är inte tillgängliga. | [ ] | [ ] |
| E3 | Bokningar: registrera den väntande betalningsposten för B0006 som betald. | Posten blir BETALD och kvar att betala blir 0 kr. | [ ] | [ ] |
| E4 | Logga in som `demo.reception` och checka ut B0006. | Utcheckningen lyckas nu. | [ ] | [ ] |
| E5 | Som `demo.ekonomi`: skapa och visa faktureringsunderlag för B0002. | Underlaget visar boenderaden (moms 12 %) och en momsfri rad för avbeställningsskydd på 300 kr. | [ ] | [ ] |
| E6 | Fakturering: exportera underlaget från E5 som JSON till en mapp utanför repot. | Filen sparas och underlaget visas som exporterat. | [ ] | [ ] |
| E7 | Statistik: välj Säsong och uppdatera. | Siffror visas utan fel. Intäkter från B0001–B0003 ingår om de ligger inom perioden. | [ ] | [ ] |

## Marknadschef (`demo.marknad`)

| ID | Steg | Förväntat resultat | Före | Efter |
|---|---|---|---|---|
| M1 | Logga in. | Startvyn är Statistik. | [ ] | [ ] |
| M2 | Kontrollera menyn. | Kunder, Bokningar och Statistik är tillgängliga. Övriga vyer är inte tillgängliga. | [ ] | [ ] |
| M3 | Kunder: öppna F10009. | Rabatten 10 % (Företagsavtal) visas. Företagsvillkoren går att ändra. | [ ] | [ ] |
| M4 | Statistik: exportera till PDF eller skriv ut. | Rapporten skapas utan fel. | [ ] | [ ] |

## Administratör (`demo.admin`)

| ID | Steg | Förväntat resultat | Före | Efter |
|---|---|---|---|---|
| A1 | Logga in. | Startvyn är Administration. Kontolistan visar de 7 demokontona. | [ ] | [ ] |
| A2 | Kontrollera menyn. | Endast Administration är tillgänglig. | [ ] | [ ] |
| A3 | Skapa konto med rollen Reception (påhittat namn). | Kontot skapas. Det går att logga in med det. | [ ] | [ ] |
| A4 | Försök skapa konto med rollen Master. | Stoppas: endast Master får skapa Master-konton. | [ ] | [ ] |
| A5 | Försök skapa ett konto med ett användarnamn som redan finns. | Stoppas: användarnamnet används redan. | [ ] | [ ] |
| A6 | Priser: lägg in nytt pris för `LOGI_RUM2` från D+1. | Priset sparas. Det gamla priset syns med Visa även historiska priser. | [ ] | [ ] |

## Master (`demo.master`)

| ID | Steg | Förväntat resultat | Före | Efter |
|---|---|---|---|---|
| X1 | Logga in. | Startvyn är Bokningar. Alla vyer i menyn är tillgängliga. | [ ] | [ ] |
| X2 | Öppna varje vy en gång. | Alla vyer laddas utan felmeddelande. | [ ] | [ ] |
| X3 | Administration: skapa konto med rollen Master. | Kontot skapas. | [ ] | [ ] |

## Anteckningar

| Datum | Städsteg | ID | Avvikelse |
|---|---|---|---|
| | | | |
