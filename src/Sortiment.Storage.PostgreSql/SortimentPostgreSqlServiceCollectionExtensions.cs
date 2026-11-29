using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Sortiment.Core.Catalog;
using Sortiment.Storage.PostgreSql.Persistence;

namespace Sortiment.Storage.PostgreSql;

/// <summary>
/// Registers the PostgreSQL storage and applies its migrations.
/// </summary>
public static class SortimentPostgreSqlServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="SortimentStore"/>, as itself and as <see cref="ICatalogReader"/>, <see cref="IProductTarget"/> and
    /// <see cref="IProductSource"/>, with a scoped lifetime:
    /// one store per unit of work, such as an HTTP request.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the options, for example the connection string from configuration.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddSortimentPostgreSql(
        this IServiceCollection services,
        Action<SortimentPostgreSqlOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<SortimentPostgreSqlOptions>()
            .Configure(configure)
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ConnectionString),
                "The Sortiment PostgreSQL connection string is not configured.");
        services.AddDbContext<SortimentDbContext>((provider, builder) =>
            SortimentDbContextOptions.Configure(
                builder,
                provider.GetRequiredService<IOptions<SortimentPostgreSqlOptions>>().Value.ConnectionString));
        services.AddScoped(provider => new SortimentStore(provider.GetRequiredService<SortimentDbContext>()));
        services.AddScoped<ICatalogReader>(provider => provider.GetRequiredService<SortimentStore>());
        services.AddScoped<IProductTarget>(provider => provider.GetRequiredService<SortimentStore>());
        services.AddScoped<IProductSource>(provider => provider.GetRequiredService<SortimentStore>());
        return services;
    }

    /// <summary>
    /// Creates or updates the catalog's tables by applying the migrations that the database does not have yet. Call it
    /// explicitly, for example when the application starts or from a deployment step; storage never migrates on its
    /// own.
    /// </summary>
    /// <param name="services">The application's services, with <see cref="AddSortimentPostgreSql"/> registered.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A task that completes when the database is up to date.</returns>
    public static async Task MigrateSortimentDatabaseAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SortimentDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
