namespace MerlAIn.Api.Books;

/// <summary>The part a process plays in importing books.</summary>
public enum ImportRole
{
    /// <summary>The HTTP API: it hands books over and, in-process, imports them.</summary>
    Api,
}

/// <summary>Names the process that imports; every lease it takes starts with this name.</summary>
public sealed record ImportIdentity(string Name);

/// <summary>Registers what a process needs to import books, according to its role and to <c>Import__Queue</c>.</summary>
public static class ImportRegistration
{
    public static IServiceCollection AddBookImport(this IServiceCollection services, IConfiguration configuration, ImportRole role)
    {
        services.AddOptions<ImportOptions>()
            .Bind(configuration.GetSection("Import"))
            .Validate(o => o.LeaseSeconds >= 3, "Import__LeaseSeconds must be at least 3.")
            .Validate(o => o.RequeueAfterSeconds >= 1, "Import__RequeueAfterSeconds must be positive.")
            .Validate(o => o.SweepIntervalSeconds >= 1, "Import__SweepIntervalSeconds must be positive.")
            .ValidateOnStart();

        services.AddSingleton(new ImportIdentity(role == ImportRole.Api ? "api" : "worker"));
        services.AddScoped<BookImporter>();

        services.AddSingleton<InProcessBookImportQueue>();
        services.AddSingleton<IBookImportQueue>(provider => provider.GetRequiredService<InProcessBookImportQueue>());
        services.AddHostedService<InProcessImportConsumer>();
        services.AddHostedService<ImportSweeper>();
        return services;
    }
}
