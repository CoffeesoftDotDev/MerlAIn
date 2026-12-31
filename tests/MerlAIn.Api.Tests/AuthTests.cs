using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MerlAIn.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace MerlAIn.Api.Tests;

public class AuthTests
{
    [Fact]
    public async Task Anonymous_requests_are_refused_and_first_use_asks_for_setup()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/books")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/threads")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        var me = await client.GetAsync("/api/v1/auth/me");
        Assert.True((await me.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("setupRequired").GetBoolean());
    }

    /// <summary>Only sign-in and session state may be reached without a session.</summary>
    [Fact]
    public void Every_operation_requires_a_session()
    {
        using var factory = new ApiFactory();
        var operations = factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(e => (Route: "/" + e.RoutePattern.RawText!.TrimStart('/'), Endpoint: e))
            .Where(o => o.Route.StartsWith("/api/v1/") || o.Route.StartsWith("/openapi/"))
            .ToList();

        var anonymous = operations
            .Where(o => o.Endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(o => o.Route)
            .Order();

        Assert.Contains(operations, o => o.Route == "/api/v1/threads/{id:guid}/messages");
        Assert.Contains(operations, o => o.Route.StartsWith("/openapi/"));
        Assert.Equal(["/api/v1/auth/login", "/api/v1/auth/me"], anonymous);
    }

    [Fact]
    public async Task Sign_in_sets_a_protected_cookie_and_sign_out_revokes_it()
    {
        using var factory = new ApiFactory();
        await factory.WithScopeAsync(async p =>
        {
            await p.GetRequiredService<AccountService>().SetupAsync("MJ", ApiFactory.Password);
            return true;
        });
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var wrong = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "mj", password = "mauvais-mot-de-passe" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "mj", password = ApiFactory.Password });
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);

        client.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/unknown")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/books")).StatusCode);
    }

    [Fact]
    public async Task Password_reset_and_expiry_close_sessions()
    {
        using var factory = new ApiFactory();
        var first = await factory.SignedInClientAsync();
        await factory.WithScopeAsync(async p =>
        {
            await p.GetRequiredService<AccountService>().ResetPasswordAsync("un-autre-mot-de-passe");
            return true;
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.GetAsync("/api/v1/books")).StatusCode);

        var token = await factory.WithScopeAsync(p => p.GetRequiredService<AccountService>().SignInAsync("mj", "un-autre-mot-de-passe"));
        var second = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        second.DefaultRequestHeaders.Add("Cookie", $"{SessionAuthenticationHandler.CookieName}={token}");
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync("/api/v1/books")).StatusCode);

        factory.Clock.Now = factory.Clock.Now.AddDays(31);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/v1/books")).StatusCode);
    }

    [Fact]
    public async Task Short_passwords_and_a_second_account_are_refused()
    {
        using var factory = new ApiFactory();
        await factory.WithScopeAsync(async p =>
        {
            var accounts = p.GetRequiredService<AccountService>();
            await Assert.ThrowsAsync<InvalidOperationException>(() => accounts.SetupAsync("mj", "court"));
            await accounts.SetupAsync("mj", ApiFactory.Password);
            await Assert.ThrowsAsync<InvalidOperationException>(() => accounts.SetupAsync("autre", ApiFactory.Password));
            return true;
        });
    }

    [Theory]
    [InlineData("http://merlain.lan", "true")]
    [InlineData("http://localhost", "false")]
    public async Task Sign_in_over_plain_http_is_refused(string baseAddress, string allowLocalhost)
    {
        using var factory = new ApiFactory();
        factory.Settings["Auth:AllowHttpLocalhost"] = allowLocalhost;
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(baseAddress) });

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "mj", password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
    }

    [Fact]
    public async Task Forwarded_https_is_trusted_only_from_a_configured_proxy()
    {
        using var factory = new ApiFactory();
        factory.Settings["Auth:AllowHttpLocalhost"] = "false";
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("http://merlain.lan") });
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "mj", password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
    }

    [Theory]
    [InlineData("127.0.0.1", "", true)]
    [InlineData("::1", "", true)]
    [InlineData("192.168.1.20", "", false)]
    [InlineData("172.18.0.1", "127.0.0.1", true)]
    [InlineData("172.18.0.1", "0.0.0.0", false)]
    [InlineData("172.18.0.1", "192.168.1.10", false)]
    public void A_localhost_host_header_is_not_enough_for_plain_http(string remote, string published, bool allowed)
    {
        var context = new DefaultHttpContext();
        context.Request.Host = new HostString("localhost", 5080);
        context.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        var options = new AuthOptions { AllowHttpLocalhost = true, PublishedAddress = published };

        Assert.Equal(allowed, AuthEndpoints.IsSecureEnough(context.Request, options));
    }

    [Fact]
    public async Task Repeated_sign_in_attempts_are_rate_limited()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 6; i++)
        {
            statuses.Add((await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "mj", password = "x" })).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
        Assert.All(statuses.Take(5), s => Assert.Equal(HttpStatusCode.Unauthorized, s));
    }
}
