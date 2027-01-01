using MerlAIn.Api.Books;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Tests;

/// <summary>What each role registers for the import, and the settings it refuses, on a bare service collection.</summary>
public class ImportRegistrationTests
{
    [Fact]
    public void The_api_with_the_in_process_queue_imports_and_sweeps_by_itself()
    {
        using var provider = Build(ImportRole.Api);

        Assert.IsType<InProcessBookImportQueue>(provider.GetRequiredService<IBookImportQueue>());
        Assert.Equal([typeof(ImportSweeper), typeof(InProcessImportConsumer)], HostedTypes(provider));
        Assert.Equal("api", provider.GetRequiredService<ImportIdentity>().Name);
    }

    [Fact]
    public void The_api_with_dapr_only_publishes()
    {
        using var provider = Build(ImportRole.Api, ("Import:Queue", "Dapr"));

        Assert.IsType<DaprBookImportQueue>(provider.GetRequiredService<IBookImportQueue>());
        Assert.Empty(HostedTypes(provider));
        Assert.Equal("api", provider.GetRequiredService<ImportIdentity>().Name);
    }

    [Fact]
    public void The_worker_subscribes_and_sweeps_and_is_named_after_its_instance()
    {
        using var first = Build(ImportRole.Worker, ("Import:Queue", "Dapr"));
        using var second = Build(ImportRole.Worker, ("Import:Queue", "Dapr"), ("Import:WorkerInstance", "2"));

        Assert.IsType<DaprBookImportQueue>(first.GetRequiredService<IBookImportQueue>());
        Assert.Equal([typeof(DaprImportSubscriber), typeof(ImportSweeper)], HostedTypes(first));
        Assert.Equal("worker", first.GetRequiredService<ImportIdentity>().Name);
        Assert.Equal("worker-2", second.GetRequiredService<ImportIdentity>().Name);
    }

    [Fact]
    public void The_worker_refuses_to_start_without_the_dapr_queue()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Build(ImportRole.Worker));

        Assert.Contains("Import__Queue=Dapr", error.Message);
    }

    [Theory]
    [InlineData("Import:LeaseSeconds", "2", "Import__LeaseSeconds")]
    [InlineData("Import:RequeueAfterSeconds", "0", "Import__RequeueAfterSeconds")]
    [InlineData("Import:SweepIntervalSeconds", "0", "Import__SweepIntervalSeconds")]
    [InlineData("Dapr:GrpcEndpoint", "sidecar:50001", "Dapr__GrpcEndpoint")]
    [InlineData("Dapr:PublishTimeoutSeconds", "0", "Dapr__PublishTimeoutSeconds")]
    [InlineData("Dapr:ResubscribeDelaySeconds", "0", "Dapr__ResubscribeDelaySeconds")]
    public void A_setting_out_of_range_is_refused_by_name(string key, string value, string name)
    {
        using var provider = Build(ImportRole.Worker, ("Import:Queue", "Dapr"), (key, value));

        var error = Assert.Throws<OptionsValidationException>(() => key.StartsWith("Import", StringComparison.Ordinal)
            ? provider.GetRequiredService<IOptions<ImportOptions>>().Value
            : (object)provider.GetRequiredService<IOptions<DaprOptions>>().Value);

        Assert.Contains(name, error.Message);
    }

    [Fact]
    public void A_worker_instance_too_long_for_the_lease_owner_is_refused_by_name()
    {
        using var longest = Build(ImportRole.Worker, ("Import:Queue", "Dapr"), ("Import:WorkerInstance", new string('w', 64)));
        using var tooLong = Build(ImportRole.Worker, ("Import:Queue", "Dapr"), ("Import:WorkerInstance", new string('w', 65)));

        Assert.Equal(64, longest.GetRequiredService<IOptions<ImportOptions>>().Value.WorkerInstance.Length);
        var error = Assert.Throws<OptionsValidationException>(() => tooLong.GetRequiredService<IOptions<ImportOptions>>().Value);

        Assert.Contains("Import__WorkerInstance", error.Message);
    }

    private static ServiceProvider Build(ImportRole role, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        var services = new ServiceCollection().AddLogging();
        services.AddBookImport(configuration, role);
        return services.BuildServiceProvider();
    }

    private static List<Type> HostedTypes(IServiceProvider provider) =>
        provider.GetServices<IHostedService>().Select(service => service.GetType()).OrderBy(type => type.Name, StringComparer.Ordinal).ToList();
}
