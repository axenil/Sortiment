using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Sortiment.Admin.Accounts;

/// <summary>
/// The endpoints of the sign-in that are not pages.
/// </summary>
internal static class AccountEndpoints
{
    /// <summary>
    /// The path of the sign-in page.
    /// </summary>
    public const string SignInPath = "/account/sign-in";

    /// <summary>
    /// The path that signs out.
    /// </summary>
    public const string SignOutPath = "/account/sign-out";

    /// <summary>
    /// Maps <see cref="SignOutPath"/>, which signs out and returns to the sign-in page. It needs a valid
    /// antiforgery token, so another site cannot sign an editor out.
    /// </summary>
    public static void MapAccountEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost(SignOutPath, SignOutAsync);

    /// <summary>
    /// Returns the address to go to after signing in: the requested one if it is within the admin, otherwise the
    /// start page.
    /// </summary>
    public static string LocalReturnUrl(string? returnUrl) =>
        returnUrl is { Length: > 0 }
        && returnUrl[0] == '/'
        && !returnUrl.StartsWith("//", StringComparison.Ordinal)
        && !returnUrl.StartsWith("/\\", StringComparison.Ordinal)
        && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative)
            ? returnUrl
            : "/";

    private static async Task<Results<RedirectHttpResult, BadRequest>> SignOutAsync(
        HttpContext context,
        IAntiforgery antiforgery)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
        {
            return TypedResults.BadRequest();
        }

        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return TypedResults.LocalRedirect($"~{SignInPath}");
    }
}
