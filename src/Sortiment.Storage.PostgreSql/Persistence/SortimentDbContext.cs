using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sortiment.Storage.PostgreSql.Persistence;

/// <summary>
/// The persistence model of a Sortiment catalog (ADR 0021). It maps rows, never Core's domain types.
/// </summary>
internal sealed class SortimentDbContext(DbContextOptions<SortimentDbContext> options) : DbContext(options)
{
    public const string Schema = "sortiment";

    public DbSet<ChannelRow> Channels => Set<ChannelRow>();

    public DbSet<AttributeRow> Attributes => Set<AttributeRow>();

    public DbSet<AttributeOptionRow> AttributeOptions => Set<AttributeOptionRow>();

    public DbSet<FamilyRow> Families => Set<FamilyRow>();

    public DbSet<FamilyAttributeRow> FamilyAttributes => Set<FamilyAttributeRow>();

    public DbSet<FamilyRequirementRow> FamilyRequirements => Set<FamilyRequirementRow>();

    public DbSet<FamilyVariantRow> FamilyVariants => Set<FamilyVariantRow>();

    public DbSet<CategoryTreeRow> CategoryTrees => Set<CategoryTreeRow>();

    public DbSet<CategoryRow> Categories => Set<CategoryRow>();

    public DbSet<AssetFamilyRow> AssetFamilies => Set<AssetFamilyRow>();

    public DbSet<ProductModelRow> ProductModels => Set<ProductModelRow>();

    public DbSet<ProductModelCategoryRow> ProductModelCategories => Set<ProductModelCategoryRow>();

    public DbSet<ProductRow> Products => Set<ProductRow>();

    public DbSet<ProductCategoryRow> ProductCategories => Set<ProductCategoryRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        ConfigureDefinitions(modelBuilder);
        ConfigureProducts(modelBuilder);
        SnakeCaseNames.Apply(modelBuilder);
    }

    /// <remarks>
    /// The unique constraint on <see cref="ProductRow.SkuKey"/> is not part of this model. It is created by the
    /// <c>AddProducts</c> migration as a deferrable constraint, checked when a transaction commits, so a batch can move
    /// a SKU from one product to another. EF Core cannot describe deferrable constraints.
    /// </remarks>
    private static void ConfigureProducts(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductModelRow>(model =>
        {
            Root(model, "product_models");
            model.Property(row => row.Values).HasColumnType("jsonb");
            model.HasOne<FamilyVariantRow>().WithMany().HasForeignKey(row => row.FamilyVariantId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ProductModelCategoryRow>(category =>
        {
            category.ToTable("product_model_categories");
            category.HasKey(row => new { row.ProductModelId, row.CategoryId });
            category.HasOne<ProductModelRow>().WithMany().HasForeignKey(row => row.ProductModelId)
                .OnDelete(DeleteBehavior.Cascade);
            category.HasOne<CategoryRow>().WithMany().HasForeignKey(row => row.CategoryId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ProductRow>(product =>
        {
            product.ToTable("products");
            product.HasKey(row => row.Id);
            product.Property(row => row.Id).ValueGeneratedNever();
            product.Property(row => row.Version).IsRowVersion().HasColumnName("xmin").HasColumnType("xid");
            product.Property(row => row.Values).HasColumnType("jsonb");
            product.HasIndex(row => row.FamilyId);
            product.HasIndex(row => row.ProductModelId);
            product.HasOne<FamilyRow>().WithMany().HasForeignKey(row => row.FamilyId)
                .OnDelete(DeleteBehavior.NoAction);
            product.HasOne<ProductModelRow>().WithMany().HasForeignKey(row => row.ProductModelId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ProductCategoryRow>(category =>
        {
            category.ToTable("product_categories");
            category.HasKey(row => new { row.ProductId, row.CategoryId });
            category.HasIndex(row => row.CategoryId);
            category.HasOne<ProductRow>().WithMany().HasForeignKey(row => row.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
            category.HasOne<CategoryRow>().WithMany().HasForeignKey(row => row.CategoryId)
                .OnDelete(DeleteBehavior.NoAction);
        });
    }

    private static void ConfigureDefinitions(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ChannelRow>(channel =>
        {
            Root(channel, "channels");
            channel.Property(row => row.Labels).HasColumnType("jsonb");
        });

        modelBuilder.Entity<AssetFamilyRow>(family =>
        {
            Root(family, "asset_families");
            family.Property(row => row.Labels).HasColumnType("jsonb");
        });

        modelBuilder.Entity<AttributeRow>(attribute =>
        {
            Root(attribute, "attributes");
            attribute.Property(row => row.Settings).HasColumnType("jsonb");
            attribute.Property(row => row.Labels).HasColumnType("jsonb");
            attribute.HasOne<AssetFamilyRow>().WithMany().HasForeignKey(row => row.AssetFamilyId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<AttributeOptionRow>(option =>
        {
            option.ToTable("attribute_options");
            option.HasKey(row => row.Id);
            option.Property(row => row.Id).ValueGeneratedNever();
            option.HasIndex(row => new { row.AttributeId, row.Code }).IsUnique();
            option.Property(row => row.Labels).HasColumnType("jsonb");
            option.HasOne<AttributeRow>().WithMany().HasForeignKey(row => row.AttributeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FamilyRow>(family =>
        {
            Root(family, "families");
            family.Property(row => row.Labels).HasColumnType("jsonb");
        });

        modelBuilder.Entity<FamilyAttributeRow>(member =>
        {
            member.ToTable("family_attributes");
            member.HasKey(row => new { row.FamilyId, row.AttributeId });
            member.HasOne<FamilyRow>().WithMany().HasForeignKey(row => row.FamilyId).OnDelete(DeleteBehavior.Cascade);
            member.HasOne<AttributeRow>().WithMany().HasForeignKey(row => row.AttributeId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<FamilyRequirementRow>(requirement =>
        {
            requirement.ToTable("family_requirements");
            requirement.HasKey(row => new { row.FamilyId, row.ChannelId, row.AttributeId });
            requirement.HasOne<FamilyRow>().WithMany().HasForeignKey(row => row.FamilyId)
                .OnDelete(DeleteBehavior.Cascade);
            requirement.HasOne<ChannelRow>().WithMany().HasForeignKey(row => row.ChannelId)
                .OnDelete(DeleteBehavior.NoAction);
            requirement.HasOne<AttributeRow>().WithMany().HasForeignKey(row => row.AttributeId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<FamilyVariantRow>(familyVariant =>
        {
            Root(familyVariant, "family_variants");
            familyVariant.Property(row => row.Labels).HasColumnType("jsonb");
            familyVariant.HasOne<FamilyRow>().WithMany().HasForeignKey(row => row.FamilyId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CategoryTreeRow>(tree =>
        {
            Root(tree, "category_trees");
            tree.Property(row => row.Labels).HasColumnType("jsonb");
        });

        modelBuilder.Entity<CategoryRow>(category =>
        {
            category.ToTable("categories");
            category.HasKey(row => row.Id);
            category.Property(row => row.Id).ValueGeneratedNever();
            category.HasIndex(row => row.Code).IsUnique();
            category.Property(row => row.Labels).HasColumnType("jsonb");
            category.HasOne<CategoryTreeRow>().WithMany().HasForeignKey(row => row.TreeId)
                .OnDelete(DeleteBehavior.Cascade);
            category.HasOne<CategoryRow>().WithMany().HasForeignKey(row => row.ParentId)
                .OnDelete(DeleteBehavior.NoAction);
        });
    }

    /// <summary>
    /// Configures the root row of a definition: its ID, its unique code and its <c>xmin</c> version (ADR 0021).
    /// </summary>
    private static void Root<TRow>(EntityTypeBuilder<TRow> entity, string table)
        where TRow : class
    {
        entity.ToTable(table);
        entity.HasKey("Id");
        entity.Property<Guid>("Id").ValueGeneratedNever();
        entity.HasIndex("Code").IsUnique();
        entity.Property<uint>("Version").IsRowVersion().HasColumnName("xmin").HasColumnType("xid");
    }
}
