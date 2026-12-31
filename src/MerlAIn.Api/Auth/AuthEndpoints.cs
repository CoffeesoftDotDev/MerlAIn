using System.Net;
using MerlAIn.Api.Answers;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Auth;

/// <summary>Sign-in, sign-out and current-user endpoints.</summary>
public static class AuthEndpoints
{
    public const string LoginRateLimitPolicy = "login";

    public sealed record LoginRequest(string? Username, string? Password);

    public sealed record CurrentUser(string Username);

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth").WithTags(ApiTags.Session);

        auth.MapGet("/me", async (HttpContext http, AccountService accounts, CancellationToken ct) =>
        {
            if (http.User.Identity?.IsAuthenticated == true)
            {
                return Results.Ok(new CurrentUser(http.User.Identity.Name!));
            }

            return Results.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                extensions: new Dictionary<string, object?> { ["setupRequired"] = !await accounts.AccountExistsAsync(ct) });
        }).AllowAnonymous()
            .WithName("getCurrentUser")
            .WithSummary("Returns the signed-in user; the 401 problem carries setupRequired before the first account exists.")
            .Produces<CurrentUser>();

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
        }).AllowAnonymous().RequireRateLimiting(LoginRateLimitPolicy)
            .WithName("login")
            .WithSummary("Opens a session and sets the session cookie.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        auth.MapPost("/logout", async (HttpContext http, AccountService accounts, ConversationStore conversations, CancellationToken ct) =>
        {
            if (http.Request.Cookies.TryGetValue(SessionAuthenticationHandler.CookieName, out var token))
            {
                await accounts.RevokeAsync(token, ct);
            }

            conversations.Forget(http.User);
            http.Response.Cookies.Delete(SessionAuthenticationHandler.CookieName);
            return Results.NoContent();
        })
            .WithName("logout")
            .WithSummary("Closes the current session and discards its conversations.")
            .Produces(StatusCodes.Status204NoContent);
    }

    /// <summary>HTTPS, or plain HTTP to localhost when explicitly allowed for development.</summary>
    public static bool IsSecureEnough(HttpRequest request, AuthOptions options) =>
        request.IsHttps || (options.AllowHttpLocalhost && IsLocalhost(request) && ComesFromThisHost(request, options));

    /// <summary>True for a direct (not proxied) request addressed to localhost.</summary>
    public static bool IsLocalhost(HttpRequest request)
    {
        var host = request.Host.Host;
        return (host is "localhost" or "127.0.0.1" or "[::1]" or "::1")
            && !request.Headers.ContainsKey("X-Forwarded-For")
            && !request.Headers.ContainsKey("X-Original-For");
    }

    /// <summary>
    /// The Host header is chosen by the client, so it cannot prove where a request comes from. A container
    /// only sees the Docker gateway and relies on the address its port is published on instead.
    /// </summary>
    private static bool ComesFromThisHost(HttpRequest request, AuthOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.PublishedAddress))
        {
            return IPAddress.TryParse(options.PublishedAddress, out var published) && IPAddress.IsLoopback(published);
        }

        var remote = request.HttpContext.Connection.RemoteIpAddress;
        return remote is null || IPAddress.IsLoopback(remote);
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
