using System.Net;
using MerlAIn.Api.Books;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MerlAIn.Api.Tests;

public sealed class ImportWorkerTests
{
    [Fact]
    public async Task The_worker_tells_anyone_whether_it_is_subscribed_and_serves_nothing_else()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<ImportSubscriptionState>();

        // As in the rest of the application: a session is required on every route that does not say otherwise.
        builder.Services.AddAuthentication().AddCookie();
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        await using var app = builder.Build();
        ImportWorkerCommand.MapHealth(app);
        await app.StartAsync();
        try
        {
            var client = app.GetTestClient();
            var state = app.Services.GetRequiredService<ImportSubscriptionState>();

            var starting = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, starting.StatusCode);
            Assert.Equal("""{"status":"not subscribed"}""", await starting.Content.ReadAsStringAsync());

            state.Subscribed = true;
            var subscribed = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.OK, subscribed.StatusCode);
            Assert.Equal("""{"status":"ok"}""", await subscribed.Content.ReadAsStringAsync());

            state.Subscribed = false;
            var lost = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, lost.StatusCode);

            var routes = ((IEndpointRouteBuilder)app).DataSources
                .SelectMany(source => source.Endpoints)
                .OfType<RouteEndpoint>()
                .Select(endpoint => endpoint.RoutePattern.RawText);
            Assert.Equal(["/health"], routes);
        }
        finally
        {
            await app.StopAsync();
        }
    }
}
