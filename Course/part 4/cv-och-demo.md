# CV-punkt och demo

## CV-punkt

> Designade och utvecklade Sortiment, ett PIM-system med öppen källkod för produktdata, med .NET 10, ASP.NET Core, EF Core och PostgreSQL med hjälp av agentdriven utveckling (Claude Code). Projektet samlar produktdata i en typad modell som validerar värden per språk och säljkanal och visar hur kompletta produkterna är innan de publiceras, och är tillgängligt på https://github.com/axenil/Sortiment.

Kortare variant:

> Designade och utvecklade ett PIM-system med öppen källkod med .NET 10, PostgreSQL och ett REST-API med hjälp av agentdriven utveckling (Claude Code). Projektet validerar produktdata per språk och säljkanal och visar vad som saknas innan publicering, och är tillgängligt på https://github.com/axenil/Sortiment.

## Demo, max 3 minuter

### Förberedelser

1. Starta Docker.
2. Töm databasen så att demon börjar från noll: stoppa AppHost och ta bort PostgreSQL-volymen (`docker volume ls`, leta efter `postgres-data`, sedan `docker volume rm <namn>`).
3. Starta `dotnet run --project src/Sortiment.AppHost` och vänta tills API:t är friskt i dashboarden.
4. Kopiera API-nyckeln från parametern `api-key` och sätt miljövariabeln `SORTIMENT_API_KEY` innan IDE:n startas.
5. Öppna `src/Sortiment.Api/Sortiment.Api.http` och kör förfrågningarna fram till och med kravet på namn och färg, så att demon börjar vid produkten.
6. Ha release-sidan på GitHub öppen i en flik.

### Manus

**0:00–1:30 Vad är byggt?** (visa live)

- En mening: Sortiment är ett PIM, ett system som håller produktdata korrekt och komplett för flera språk och säljkanaler, byggt som NuGet-paket med ett HTTP-API.
- Skapa produkten TS-001 med svenskt namn, färg och vikt. Peka på svaret: 100 % komplett på svenska, 50 % på engelska, och att `name` saknas.
- Skicka en okänd färg: 422, och felet pekar ut exakt fält, `values[0].value.option`.
- Sätt det engelska namnet: produkten blir komplett.
- Skicka en ändring med den gamla versionen: 412. Ingen kan skriva över någon annans ändring av misstag.
- Visa release-sidan: paketen och API:t går att ladda ner, byggda av en pipeline när en tagg pushas.

**1:30–2:30 Hur hjälpte AI konkret?** (ett exempel)

- Arbetssättet: varje funktion började som ett arkitekturbeslut (ADR) som agenten skrev och jag granskade innan någon kod skrevs. Visa ADR 0022 om HTTP-API:t en sekund.
- Exemplet: i poleringen gick agenten igenom hela kodbasen och hittade att API:t startade utan anslutningssträng och sedan gav ett 500-fel med ett meddelande som inte sa vad som var fel. Nu vägrar API:t starta och säger exakt vilken inställning som saknas. Agenten skrev också testet som bevisar det.
- Siffra att nämna: drygt 700 automatiska tester, varav integrationstester mot riktig PostgreSQL i Docker.

**2:30–3:00 Vad gör jag annorlunda nästa gång?**

- Sätta upp release och deployment första veckan, inte sist, så att det alltid finns något att visa.
- Tidsboxa: jag valde att göra kärnmodellen grundligt, och admin-gränssnittet hann inte bli klart. Nästa gång bygger jag en tunn version av hela kedjan först och fördjupar sedan.
