using MerlAIn.Api.Search;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Tests;

/// <summary>What each role and transport register for the search port, and the settings they refuse, on a bare service collection.</summary>
public class SearchRegistrationTests
{
    [Fact]
    public void A_client_calls_the_engine_itself_unless_told_otherwise()
    {
        using var provider = Build(SearchRole.Client);

        Assert.IsType<TracedSectionSearch>(provider.GetRequiredService<ISectionSearch>());
        Assert.NotNull(provider.GetService<MeilisearchSectionSearch>());
    }

    [Fact]
    public void A_client_with_dapr_reaches_the_search_service_and_has_no_engine_client()
    {
        using var provider = Build(SearchRole.Client, ("Search:Transport", "Dapr"));

        Assert.IsType<DaprSectionSearch>(provider.GetRequiredService<ISectionSearch>());
        Assert.Null(provider.GetService<MeilisearchSectionSearch>());
    }

    [Fact]
    public void The_search_service_is_the_engine()
    {
        using var provider = Build(SearchRole.Service, ("Search:Transport", "InProcess"));

        Assert.IsType<TracedSectionSearch>(provider.GetRequiredService<ISectionSearch>());
        Assert.NotNull(provider.GetService<MeilisearchSectionSearch>());
    }

    [Fact]
    public void The_search_service_refuses_to_call_itself()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Build(SearchRole.Service, ("Search:Transport", "Dapr")));

        Assert.Contains("Search__Transport=InProcess", error.Message);
    }

    [Theory]
    [InlineData("Search:QueryTimeoutSeconds", "0", "Search__QueryTimeoutSeconds")]
    [InlineData("Search:IndexTimeoutSeconds", "-1", "Search__IndexTimeoutSeconds")]
    [InlineData("Search:ServiceAppId", "merlain/search", "Search__ServiceAppId")]
    [InlineData("Search:ServiceAppId", "merlain search", "Search__ServiceAppId")]
    [InlineData("Search:ServiceAppId", "", "Search__ServiceAppId")]
    public void A_search_setting_out_of_range_is_refused_by_name(string key, string value, string name)
    {
        using var provider = Build(SearchRole.Client, (key, value));

        var error = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<SearchOptions>>().Value);

        Assert.Contains(name, error.Message);
    }

    [Theory]
    [InlineData("localhost:3500")]
    [InlineData("ftp://sidecar:3500")]
    [InlineData("")]
    public void A_sidecar_address_that_is_not_http_is_refused_by_name(string address)
    {
        using var provider = Build(SearchRole.Client, ("Search:Transport", "Dapr"), ("Dapr:HttpEndpoint", address));

        var error = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<DaprOptions>>().Value);

        Assert.Contains("Dapr__HttpEndpoint", error.Message);
    }

    private static ServiceProvider Build(SearchRole role, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        var services = new ServiceCollection().AddLogging();
        services.AddSectionSearch(configuration, role);
        return services.BuildServiceProvider();
    }
}
