using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Auth;

/// <summary>Sign-in, sign-out and current-user endpoints.</summary>
public static class AuthEndpoints
{
    public const string LoginRateLimitPolicy = "login";

    public sealed record LoginRequest(string? Username, string? Password);

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");

        auth.MapGet("/me", async (HttpContext http, AccountService accounts, CancellationToken ct) =>
        {
            if (http.User.Identity?.IsAuthenticated == true)
            {
                return Results.Ok(new { username = http.User.Identity.Name });
            }

            return Results.Json(new { setupRequired = !await accounts.AccountExistsAsync(ct) }, statusCode: StatusCodes.Status401Unauthorized);
        }).AllowAnonymous();

        auth.MapPost("/login", async (LoginRequest request, HttpContext http, AccountService accounts, IOptions<AuthOptions> options, CancellationToken ct) =>
        {
            if (!IsSecureEnough(http.Request, options.Value))
            {
                return Results.Problem("Connexion refusée sans HTTPS.", statusCode: StatusCodes.Status403Forbidden);
            }

            var token = await accounts.SignInAsync(request.Username ?? "", request.Password ?? "", ct);
            if (token is null)
            {
                return Results.Problem("Identifiant ou mot de passe incorrect.", statusCode: StatusCodes.Status401Unauthorized);
            }

            http.Response.Cookies.Append(SessionAuthenticationHandler.CookieName, token, CookieOptions(options.Value));
            return Results.NoContent();
        }).AllowAnonymous().RequireRateLimiting(LoginRateLimitPolicy);

        auth.MapPost("/logout", async (HttpContext http, AccountService accounts, CancellationToken ct) =>
        {
            if (http.Request.Cookies.TryGetValue(SessionAuthenticationHandler.CookieName, out var token))
            {
                await accounts.RevokeAsync(token, ct);
            }

            http.Response.Cookies.Delete(SessionAuthenticationHandler.CookieName);
            return Results.NoContent();
        });
    }

    /// <summary>HTTPS, or plain HTTP to localhost when explicitly allowed for development.</summary>
    public static bool IsSecureEnough(HttpRequest request, AuthOptions options) =>
        request.IsHttps || (options.AllowHttpLocalhost && IsLocalhost(request));

    /// <summary>True for a direct (not proxied) request addressed to localhost.</summary>
    public static bool IsLocalhost(HttpRequest request)
    {
        var host = request.Host.Host;
        return (host is "localhost" or "127.0.0.1" or "[::1]" or "::1")
            && !request.Headers.ContainsKey("X-Forwarded-For")
            && !request.Headers.ContainsKey("X-Original-For");
    }

    private static CookieOptions CookieOptions(AuthOptions options) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        MaxAge = TimeSpan.FromDays(options.SessionDays),
        IsEssential = true,
    };
}
