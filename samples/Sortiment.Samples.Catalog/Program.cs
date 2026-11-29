using Sortiment.Core.Catalog;
using Sortiment.Core.Families;
using Sortiment.Samples.Catalog;

// Sets up a small clothing catalog in memory, imports a supplier file twice (once for real, once as a dry run with
// mistakes in it), and writes a web shop feed with completeness per locale.
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, args) =>
{
    args.Cancel = true;
    cancellation.Cancel();
};

var definitions = new Definitions();
var catalog = new InMemoryCatalog();
catalog.Add(definitions.WebShop);
catalog.Add(definitions.Print);
foreach (var attribute in definitions.Attributes)
{
    catalog.Add(attribute);
}

catalog.Add(definitions.TShirts);
catalog.Add(definitions.ByColorAndSize);
catalog.Add(definitions.Categories);

var schema = await catalog.FindVariantSchemaAsync(FamilyVariantCode.Parse("by_color_and_size"), cancellation.Token)
    ?? throw new InvalidOperationException("The family variant is missing from the catalog.");
var import = new SupplierImport(catalog, schema);

SupplierRow[] firstDelivery =
[
    new("TS-LINEN-RED-S", "linen_tee", "Linnetröja", "Luftig t-tröja i linne.", "red", "s", "7350000000011", 180m),
    new("TS-LINEN-RED-M", "linen_tee", "Linnetröja", "Luftig t-tröja i linne.", "red", "m", "7350000000028", 190m),
    new("TS-LINEN-BLUE-S", "linen_tee", "Linnetröja", "Luftig t-tröja i linne.", "blue", "s", "7350000000035", 180m),
    new("TS-LINEN-BLUE-M", "linen_tee", "Linnetröja", "Luftig t-tröja i linne.", "blue", "m", "7350000000042", 190m),
];
var delivered = await import.RunAsync(firstDelivery, dryRun: false, cancellation.Token);
delivered.WriteTo(Console.Out, "Import of the first delivery");

SupplierRow[] correction =
[
    new("ts-linen-red-m", "linen_tee", "Linnetröja", null, "red", "m", "7350000000028", 185m),
    new("TS-LINEN-GREEN-M", "linen_tee", "Linnetröja", null, "green", "m", "7350000000059", 190m),
];
var corrected = await import.RunAsync(correction, dryRun: true, cancellation.Token);
corrected.WriteTo(Console.Out, "Dry run of a correction");

await new ChannelFeed(catalog, Console.Out).WriteAsync(definitions.WebShop, cancellation.Token);
