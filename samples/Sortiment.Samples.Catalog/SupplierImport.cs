using Sortiment.Core;
using Sortiment.Core.Attributes;
using Sortiment.Core.Catalog;
using Sortiment.Core.Families;
using Sortiment.Core.Measurements;
using Sortiment.Core.Products;
using Sortiment.Core.Values;

namespace Sortiment.Samples.Catalog;

/// <summary>
/// One row of a supplier's product file: a t-shirt variant and the model it belongs to.
/// </summary>
internal sealed record SupplierRow(
    string Sku,
    string Model,
    string Name,
    string? Description,
    string Color,
    string Size,
    string Gtin,
    decimal WeightInGrams);

/// <summary>
/// What an import did, or would do in a dry run.
/// </summary>
/// <remarks>Products from rows that failed are not counted.</remarks>
internal sealed record ImportReport(int Created, int Updated, int Unchanged, IReadOnlyList<string> Problems, bool Saved)
{
    public void WriteTo(TextWriter output, string title)
    {
        output.WriteLine($"{title}:");
        output.WriteLine(
            $"  {Created} created, {Updated} updated, {Unchanged} unchanged, " +
            (Saved ? "saved." : "nothing saved."));
        foreach (var problem in Problems)
        {
            output.WriteLine($"  {problem}");
        }

        output.WriteLine();
    }
}

/// <summary>
/// A minimal import of supplier rows through <see cref="IProductTarget"/>: load the batch, apply each row with the
/// domain API, and save the batch unless it is a dry run or a row failed. A real import engine adds column mapping,
/// file formats and batching on top of the same steps.
/// </summary>
internal sealed class SupplierImport(IProductTarget target, VariantSchema schema)
{
    private static readonly AttributeCode Name = AttributeCode.Parse("name");
    private static readonly AttributeCode Description = AttributeCode.Parse("description");
    private static readonly AttributeCode Color = AttributeCode.Parse("color");
    private static readonly AttributeCode Size = AttributeCode.Parse("size");
    private static readonly AttributeCode Gtin = AttributeCode.Parse("gtin");
    private static readonly AttributeCode Weight = AttributeCode.Parse("weight");

    public async Task<ImportReport> RunAsync(
        IReadOnlyList<SupplierRow> rows,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        var problems = new List<string>();
        var skus = rows.Select(row => Sku.Create(row.Sku)).Where(sku => sku.IsSuccess).Select(sku => sku.Value).ToList();
        var models = rows.Select(row => ProductModelCode.Create(row.Model))
            .Where(code => code.IsSuccess)
            .Select(code => code.Value)
            .ToList();
        var batch = await target.LoadAsync(skus, models, cancellationToken);
        var before = batch.Products.ToDictionary(product => product.Id, product => product.Values.ToList());

        var failed = new HashSet<Sku>();
        for (var index = 0; index < rows.Count; index++)
        {
            var errors = Apply(rows[index], batch);
            if (errors.Count > 0 && Sku.Create(rows[index].Sku) is { IsSuccess: true } failedSku)
            {
                failed.Add(failedSku.Value);
            }

            problems.AddRange(errors.Select(error => $"Row {index + 1}: {error.Message} [{error.Code}]"));
        }

        var applied = batch.Products.Where(product => !failed.Contains(product.Sku)).ToList();
        var created = applied.Count(product => !before.ContainsKey(product.Id));
        var updated = applied.Count(product =>
            before.TryGetValue(product.Id, out var values) && !values.SequenceEqual(product.Values));
        var unchanged = applied.Count - created - updated;

        if (dryRun || problems.Count > 0)
        {
            return new ImportReport(created, updated, unchanged, problems, Saved: false);
        }

        var saved = await target.SaveAsync(batch, cancellationToken);
        problems.AddRange(saved.Errors.Select(error => $"{error.Message} [{error.Code}]"));
        return new ImportReport(created, updated, unchanged, problems, saved.IsSuccess);
    }

    private List<ResultError> Apply(SupplierRow row, ProductBatch batch)
    {
        var sku = Sku.Create(row.Sku);
        var modelCode = ProductModelCode.Create(row.Model);
        if (sku.IsFailure || modelCode.IsFailure)
        {
            return [.. sku.Errors, .. modelCode.Errors];
        }

        var model = batch.FindProductModel(modelCode.Value);
        if (model is null)
        {
            model = ProductModel.Create(modelCode.Value, schema).Value;
            batch.Add(model);
        }

        var variant = batch.FindProduct(sku.Value);
        var context = new VariantContext(schema, model);
        if (variant is null)
        {
            variant = Product.CreateVariant(sku.Value, context).Value;
            batch.Add(variant);
        }

        var swedish = ValueScope.ForLocale(Definitions.Swedish);
        var grams = MeasurementFamilies.Weight.FindUnit(UnitCode.Parse("g"))!.Id;
        Result[] results =
        [
            model.SetValue(schema, Name, swedish, new TextValue(row.Name)),
            row.Description is null
                ? Result.Success()
                : model.SetValue(schema, Description, swedish, new TextValue(row.Description)),
            SetOption(variant, context, Color, row.Color),
            SetOption(variant, context, Size, row.Size),
            variant.SetValue(context, Gtin, ValueScope.Global, new TextValue(row.Gtin)),
            variant.SetValue(context, Weight, ValueScope.Global, new MeasurementValue(row.WeightInGrams, grams)),
        ];
        return results.SelectMany(result => result.Errors).ToList();
    }

    private Result SetOption(Product variant, VariantContext context, AttributeCode attribute, string code)
    {
        var optionCode = AttributeOptionCode.Create(code);
        if (optionCode.IsFailure)
        {
            return Result.Failure(optionCode.Errors);
        }

        var settings = schema.FamilySchema.FindAttribute(attribute)!.SettingsAs<SelectSettings>();
        var option = settings.FindOption(optionCode.Value);
        return option is null
            ? Result.Failure(new ResultError(
                    "import.unknown_option",
                    $"Attribute '{attribute}' has no option '{code}'.")
                .WithContext(ErrorContextKeys.Attribute, attribute.Value)
                .WithContext(ErrorContextKeys.Option, code))
            : variant.SetValue(context, attribute, ValueScope.Global, new SingleSelectValue(option.Id));
    }
}
