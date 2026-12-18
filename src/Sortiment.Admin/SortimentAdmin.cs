using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using MudBlazor.Services;
using Sortiment.Admin.Accounts;
using Sortiment.Admin.Api;
using Sortiment.Admin.Components;
using Sortiment.ServiceDefaults;

namespace Sortiment.Admin;

/// <summary>
/// Builds the admin (ADR 0023).
/// </summary>
internal static class SortimentAdmin
{
    /// <summary>
    /// The name of the sign-in cookie.
    /// </summary>
    public const string CookieName = "sortiment-admin";

    public static WebApplication Build(string[] args)
    {
        // The application name is set so that the admin finds its static assets when another assembly starts it.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(SortimentAdmin).Assembly.GetName().Name,
        });
        builder.AddServiceDefaults(ApiClientRegistration.ConfigureResilience);

        builder.Services.AddOptions<AdminOptions>()
            .BindConfiguration(AdminOptions.Section)
            .Validate(
                options => options.Accounts.Count > 0,
                $"No account is configured under '{AdminOptions.Section}:Accounts', so no one could sign in. Add one with a name and a password hash from the '{PasswordCommand.Name}' command.")
            .Validate(
                options => options.Accounts.All(account => !string.IsNullOrWhiteSpace(account.Name) && PasswordHash.IsValid(account.PasswordHash)),
                $"Every account needs a name and a password hash from the '{PasswordCommand.Name}' command.")
            .Validate(
                options => options.Accounts.DistinctBy(account => account.Name.Trim(), StringComparer.OrdinalIgnoreCase).Count() == options.Accounts.Count,
                "Two accounts have the same name.")
            .ValidateOnStart();
        builder.Services.AddSingleton<AccountVerifier>();
        builder.Services.AddSortimentApiClient();

        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = true;
                options.LoginPath = AccountEndpoints.SignInPath;
            });
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddCascadingAuthenticationState();

        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        builder.Services.AddMudServices();

        var app = builder.Build();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/error", createScopeForErrors: true);
            app.UseHsts();
        }

        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();

        app.MapStaticAssets().AllowAnonymous();
        app.MapDefaultEndpoints();
        app.MapAccountEndpoints();
        app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

        return app;
    }
}
