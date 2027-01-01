using System.Text.Json;
using System.Text.Json.Serialization;

namespace MerlAIn.Api;

/// <summary>
/// The JSON settings of every consumer of the API's wire types: the host, the client of the search service, the
/// hosts of the tests and the generator of the contracts. They all call <see cref="Configure"/>, so none of them can
/// drift from the others.
/// </summary>
public static class ApiJson
{
    /// <summary>Applies the settings: enums travel as their names and numbers stay numbers.</summary>
    public static void Configure(JsonSerializerOptions options)
    {
        options.Converters.Add(new JsonStringEnumConverter());
        // Numbers stay numbers in the OpenAPI contract instead of "integer or string".
        options.NumberHandling = JsonNumberHandling.Strict;
    }
}
