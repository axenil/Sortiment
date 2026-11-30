# Polering: granskning av kodbasen

Granskningen gick igenom hela kodbasen efter fem kategorier: felhantering för externa anrop, otydliga felmeddelanden, ohanterade kantfall, dokumentation av komplex kod och hårdkodade värden. Fem fynd är åtgärdade i samma commit som den här filen; resten är listade med en konkret åtgärd.

## Åtgärdade

| # | Kategori | Fil och rad | Fynd | Åtgärd |
|---|---|---|---|---|
| 1 | Felhantering, externa anrop | `src/Sortiment.Api/SortimentApi.cs:45` | Utan anslutningssträng startade API:t ändå, och varje anrop gav sedan 500 med ett felmeddelande som inte nämnde vilken inställning som saknades. | API:t validerar anslutningssträngen vid start och vägrar starta, med ett meddelande som namnger `ConnectionStrings:sortiment` och miljövariabeln. Testat i `StartupTests`. |
| 2 | Felhantering, externa anrop | `src/Sortiment.Api/SortimentApi.cs:145` | Om PostgreSQL inte gick att nå när migreringarna kördes vid start kraschade API:t med ett rått Npgsql-undantag. | Felet loggas som kritiskt med vad som ska kontrolleras (att PostgreSQL kör och att anslutningssträngen stämmer) innan undantaget kastas vidare. |
| 3 | Otydliga felmeddelanden | `src/Sortiment.Api/Http/ApiProblems.cs:70` | Fel som ramverket rapporterar, som trasig JSON eller saknad nyckel, fick statusens namn som meddelande, till exempel "Bad Request". | Varje sådan status har ett meddelande som säger vad klienten kan göra, till exempel att kroppen måste vara giltig JSON eller att nyckeln skickas som `Bearer <nyckel>`. Testat i `ChannelApiTests` och `HostingTests`. |
| 4 | Kantfall, ogiltig indata | `src/Sortiment.Api/Products/Values.cs:70` | `PUT /products/{sku}/values` med en tom lista sparade en ny version utan att något ändrades. | En ändring av värden kräver minst ett värde, annars 400. Testat i `ProductApiTests`. |
| 5 | Kantfall, konfiguration | `src/Sortiment.Api/SortimentApi.cs:133` | Utan konfigurerade API-nycklar startade API:t tyst och avvisade sedan alla anrop med 401. | En varning loggas vid start som säger att inga nycklar finns och var de konfigureras. |

## Kvar att åtgärda

| # | Kategori | Fil och rad | Fynd | Åtgärd |
|---|---|---|---|---|
| 6 | Kantfall, ogiltig indata | `src/Sortiment.Api/SortimentApi.cs:63` | Okända fält i en JSON-kropp ignoreras, så ett felstavat fält som `valeus` ger ett missvisande fel om att `values` saknas. | Sätt `UnmappedMemberHandling.Disallow` så att okända fält ger 400 med fältets namn, efter att ha bestämt om klienter får skicka med skrivskyddade fält som `id`. |
| 7 | Kantfall, samtidighet | `src/Sortiment.Api/Products/ProductService.cs:528` | Att två varianter av en modell har olika axelvärden kontrolleras före sparandet. Två samtidiga anrop kan ändå skapa samma kombination. | Lagra kombinationens nyckel per variant och lägg ett unikt index på modell och nyckel i en ny migrering, så att databasen avgör. |
| 8 | Prestanda, externa anrop | `src/Sortiment.Api/Products/ProductCatalog.cs:46` | Varje produktanrop läser alla attribut, kanaler och kategoriträd. Med stora kataloger blir det onödigt mycket data per anrop. | Läs bara de definitioner som anropet refererar till, eller cacha dem med versionen som ogiltigförklaring. |
| 9 | Hårdkodade värden | `src/Sortiment.Storage.PostgreSql/SortimentStore.Products.cs:18` | Sidstorleken vid strömning av produkter är fast 500. | Gör den till en inställning i `SortimentPostgreSqlOptions` om export av stora kataloger behöver justera den. |
| 10 | Hårdkodade värden | `src/Sortiment.Api/Http/Paging.cs:20` | Standard- och maxgränsen för sidor (50 och 100) är konstanter. | Behåll: de är en del av API-kontraktet i ADR 0022 och står i dokumentationen. En ändring ska vara ett beslut, inte en inställning. |
