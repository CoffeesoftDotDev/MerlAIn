using System.ClientModel;
using System.ClientModel.Primitives;
using Azure.Identity;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Responses;

namespace MerlAIn.Api.Agent;

/// <summary>No model provider is configured; search and PDF reading keep working.</summary>
public sealed class ModelNotConfiguredException()
    : Exception("Aucun fournisseur de modèle n'est configuré (Model__Endpoint, Model__Name et une clé ou un secret client).");

/// <summary>Builds the chat client for the configured OpenAI-compatible provider.</summary>
public static class ModelClientFactory
{
    public static IChatClient Create(IOptions<ModelOptions> options)
    {
        var model = options.Value;
        if (!model.IsConfigured)
        {
            return new UnconfiguredChatClient();
        }

        var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(model.Endpoint) };
#pragma warning disable OPENAI001, MAAI001 // Entra token auth and the Responses adapter are still marked experimental.
        var client = string.IsNullOrWhiteSpace(model.ApiKey)
            ? new OpenAIClient(
                new BearerTokenPolicy(new ClientSecretCredential(model.TenantId, model.ClientId, model.ClientSecret), model.Scope),
                clientOptions)
            : new OpenAIClient(new ApiKeyCredential(model.ApiKey), clientOptions);

        // Provider-side storage is disabled so conversation history lives only in server memory.
        return model.Api.Equals("chat", StringComparison.OrdinalIgnoreCase)
            ? client.GetChatClient(model.Name).AsIChatClient()
            : client.GetResponsesClient().AsIChatClientWithStoredOutputDisabled(model.Name, includeReasoningEncryptedContent: false);
#pragma warning restore OPENAI001, MAAI001
    }

    private sealed class UnconfiguredChatClient : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new ModelNotConfiguredException();

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new ModelNotConfiguredException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}

/// <summary>Explains provider failures without leaking secrets or payloads.</summary>
public static class ModelErrors
{
    public static string Describe(Exception exception) => exception switch
    {
        ModelNotConfiguredException => exception.Message,
        Azure.Identity.AuthenticationFailedException => "Identifiants du fournisseur de modèle refusés (secret client Entra).",
        ClientResultException { Status: 401 } => "Identifiants du fournisseur de modèle refusés (401).",
        ClientResultException { Status: 403 } => "Permission refusée par le fournisseur de modèle (403).",
        ClientResultException { Status: 404 } => "Modèle ou déploiement introuvable chez le fournisseur (404).",
        ClientResultException { Status: 400 } => "Requête incompatible avec ce modèle ou cette API (400) ; vérifiez Model__Api.",
        ClientResultException { Status: 429 } => "Le fournisseur de modèle limite les requêtes (429) ; réessayez.",
        ClientResultException { Status: 0 } => "Le fournisseur de modèle est injoignable.",
        ClientResultException result => $"Le fournisseur de modèle a renvoyé une erreur ({result.Status}).",
        HttpRequestException => "Le fournisseur de modèle est injoignable.",
        TaskCanceledException => "Le fournisseur de modèle n'a pas répondu à temps.",
        AggregateException { InnerException: { } inner } => Describe(inner),
        _ => "Le fournisseur de modèle a échoué.",
    };

    public static bool IsProviderError(Exception exception) =>
        exception is ModelNotConfiguredException or ClientResultException or HttpRequestException or Azure.Identity.AuthenticationFailedException
        || (exception is TaskCanceledException)
        || (exception is AggregateException { InnerException: { } inner } && IsProviderError(inner));
}
