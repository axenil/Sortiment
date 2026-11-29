using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Sortiment.Storage.PostgreSql.Persistence;

/// <summary>
/// Configures the context the same way for the application and for the <c>dotnet ef</c> tools.
/// </summary>
internal static class SortimentDbContextOptions
{
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("ef_migrations_history", SortimentDbContext.Schema))
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
}

/// <summary>
/// Lets <c>dotnet ef migrations add</c> create the context without an application. Creating migrations does not
/// connect to a database, so the connection string only names a local one.
/// </summary>
internal sealed class SortimentDbContextFactory : IDesignTimeDbContextFactory<SortimentDbContext>
{
    public SortimentDbContext CreateDbContext(string[] args) =>
        new((DbContextOptions<SortimentDbContext>)SortimentDbContextOptions
            .Configure(new DbContextOptionsBuilder<SortimentDbContext>(), "Host=localhost;Database=sortiment")
            .Options);
}
