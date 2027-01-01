using System.Text.Json.Nodes;
using MerlAIn.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace MerlAIn.Api;

/// <summary>Resource tags of the API, grouped by module in <see cref="OpenApiMetadata"/>.</summary>
internal static class ApiTags
{
    public const string Session = "Session";
    public const string Status = "Status";
    public const string Books = "Books";
    public const string Search = "Search";
    public const string Conversations = "Conversations";
}

/// <summary>Describes the contract as the public API reference shows it.</summary>
internal static class OpenApiMetadata
{
    private const string SessionScheme = "session";

    public static Task DescribeDocumentAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info.Title = "MerlAIn API";
        document.Info.Description = """
            HTTP API of MerlAIn, a self-hosted assistant for tabletop rulebooks. Calls are grouped by module:
            **MerlAIn Core** (session and status) and **MerlAIn Grimoire** (books, search and conversations).

            Sign in with `POST /api/v1/auth/login`, then send the session cookie it sets. Only login,
            `GET /api/v1/auth/me` and `GET /health` accept calls without it. Errors are `application/problem+json`.
            """.ReplaceLineEndings("\n");
        // The server URL depends on the request; without it the committed contract stays stable.
        document.Servers?.Clear();
        document.Tags = new HashSet<OpenApiTag>
        {
            new() { Name = ApiTags.Session, Description = "Sign in, sign out and read the current user." },
            new() { Name = ApiTags.Status, Description = "Optional capabilities and the liveness probe." },
            new() { Name = ApiTags.Books, Description = "Upload PDF rulebooks, follow and retry their import, download them." },
            new() { Name = ApiTags.Search, Description = "Cited passages from the imported books." },
            new() { Name = ApiTags.Conversations, Description = "Questions and cited answers, kept 30 days after the last exchange." },
        };
        document.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        document.Extensions["x-tagGroups"] = new JsonNodeExtension(new JsonArray(
            new JsonObject { ["name"] = "MerlAIn Core", ["tags"] = new JsonArray(ApiTags.Session, ApiTags.Status) },
            new JsonObject { ["name"] = "MerlAIn Grimoire", ["tags"] = new JsonArray(ApiTags.Books, ApiTags.Search, ApiTags.Conversations) }));
        document.AddComponent(SessionScheme, new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Cookie,
            Name = SessionAuthenticationHandler.CookieName,
            Description = "Session cookie set by `POST /api/v1/auth/login`.",
        });
        return Task.CompletedTask;
    }

    public static Task RequireSessionAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (!context.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
        {
            operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(SessionScheme, context.Document)] = [] }];
        }

        return Task.CompletedTask;
    }
}
