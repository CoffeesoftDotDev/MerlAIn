using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;

namespace MerlAIn.Api.Tests;

public class ContractTests
{
    private const string UpdateVariable = "MERLAIN_UPDATE_OPENAPI";

    [Fact]
    public async Task The_published_contract_matches_the_committed_snapshot()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();
        var actual = JsonNode.Parse(await client.GetStringAsync("/openapi/v1.json"))!;

        await AssertMatchesSnapshotAsync("API", "openapi/merlain-api-v1.json", actual);
    }

    [Fact]
    public async Task The_internal_search_contract_matches_the_committed_snapshot()
    {
        await using var app = await SearchServiceHost.StartAsync(new RecordingSearch(), describe: true);
        var actual = JsonNode.Parse(await app.GetTestClient().GetStringAsync("/openapi/search-v1.json"))!;

        await AssertMatchesSnapshotAsync("search service", "internal/merlain-search-v1.json", actual);
    }

    [Fact]
    public async Task The_contract_requires_a_session()
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Errors_are_problem_documents()
    {
        using var factory = new ApiFactory();
        var anonymous = factory.CreateClient();
        var client = await factory.SignedInClientAsync();

        await AssertProblemAsync(HttpStatusCode.Unauthorized, await anonymous.GetAsync("/api/v1/books"));
        await AssertProblemAsync(HttpStatusCode.NotFound, await client.GetAsync($"/api/v1/books/{Guid.NewGuid()}"));
        await AssertProblemAsync(HttpStatusCode.NotFound, await client.GetAsync("/api/unknown"));
        await AssertProblemAsync(HttpStatusCode.BadRequest, await anonymous.PostAsync(
            "/api/v1/auth/login", new StringContent("{ not json", Encoding.UTF8, "application/json")));
        await AssertProblemAsync(HttpStatusCode.BadRequest, await client.PostAsJsonAsync("/api/v1/books", new { file = "x" }));
    }

    private static async Task AssertProblemAsync(HttpStatusCode status, HttpResponseMessage response)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal((int)status, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetInt32());
    }

    private static async Task AssertMatchesSnapshotAsync(string name, string file, JsonNode actual)
    {
        var path = Path.Combine(RepositoryRoot(), "contracts", file.Replace('/', Path.DirectorySeparatorChar));
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            var options = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, actual.ToJsonString(options) + "\n");
        }

        Assert.True(
            File.Exists(path) && JsonNode.DeepEquals(JsonNode.Parse(await File.ReadAllTextAsync(path)), actual),
            $"The {name} contract changed. Review it, then regenerate contracts/{file} with {UpdateVariable}=1 dotnet test.");
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MerlAIn.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("MerlAIn.slnx not found above the test directory.");
    }
}
