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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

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

        SnakeCaseNames.Apply(modelBuilder);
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
