using Amazon.S3;
using MerlAIn.Api;
using MerlAIn.Api.Books;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Tests;

public class S3BookFileStoreContractTests
{
    private const int MultipartObjectSize = 11 * 1024 * 1024;

    [S3ProviderFact("GARAGE")]
    public Task Garage_satisfies_the_S3_storage_contract() => SatisfyContractAsync("GARAGE");

    [S3ProviderFact("VERSITYGW")]
    public Task VersityGW_satisfies_the_S3_storage_contract() => SatisfyContractAsync("VERSITYGW");

    private static async Task SatisfyContractAsync(string provider)
    {
        var options = ReadOptions(provider);
        using var store = new S3BookFileStore(Options.Create(options));
        var prefix = $"contract-{Guid.NewGuid():N}/";
        var simpleKey = $"{prefix}{Guid.NewGuid():N}";
        var multipartKey = $"{prefix}{Guid.NewGuid():N}";
        var directory = Path.Combine(Path.GetTempPath(), $"merlain-s3-contract-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);

        try
        {
            var simpleBytes = new byte[257];
            Random.Shared.NextBytes(simpleBytes);
            var simplePath = Path.Combine(directory, "simple.pdf");
            var downloadedPath = Path.Combine(directory, "downloaded.pdf");
            var rangePath = Path.Combine(directory, "range.bin");
            await File.WriteAllBytesAsync(simplePath, simpleBytes);

            await store.SaveAsync(simpleKey, simplePath);
            Assert.True(await store.BucketExistsAsync());
            var metadata = await store.GetMetadataAsync(simpleKey);
            Assert.NotNull(metadata);
            Assert.Equal(simpleBytes.LongLength, metadata.ContentLength);
            Assert.Equal("application/pdf", metadata.ContentType);
            Assert.False(string.IsNullOrWhiteSpace(metadata.ETag));

            await store.DownloadAsync(simpleKey, downloadedPath);
            Assert.Equal(simpleBytes, await File.ReadAllBytesAsync(downloadedPath));

            const int rangeStart = 11;
            const int rangeEnd = 37;
            await store.DownloadRangeAsync(simpleKey, rangeStart, rangeEnd, rangePath);
            Assert.Equal(simpleBytes[rangeStart..(rangeEnd + 1)], await File.ReadAllBytesAsync(rangePath));

            var multipartBytes = new byte[MultipartObjectSize];
            Random.Shared.NextBytes(multipartBytes);
            var multipartPath = Path.Combine(directory, "multipart.pdf");
            var multipartDownloadPath = Path.Combine(directory, "multipart-downloaded.pdf");
            await File.WriteAllBytesAsync(multipartPath, multipartBytes);
            await store.SaveMultipartAsync(multipartKey, multipartPath);

            var multipartMetadata = await store.GetMetadataAsync(multipartKey);
            Assert.NotNull(multipartMetadata);
            Assert.Equal(multipartBytes.LongLength, multipartMetadata.ContentLength);
            await store.DownloadAsync(multipartKey, multipartDownloadPath);
            Assert.Equal(multipartBytes, await File.ReadAllBytesAsync(multipartDownloadPath));

            var listedKeys = new List<string>();
            string? continuationToken = null;
            do
            {
                var page = await store.ListAsync(prefix, continuationToken, maxKeys: 1);
                listedKeys.AddRange(page.Objects.Select(item => item.Key));
                continuationToken = page.IsTruncated ? page.ContinuationToken : null;
                Assert.False(page.IsTruncated && continuationToken is null);
            }
            while (continuationToken is not null);

            Assert.Equal(new[] { simpleKey, multipartKey }.Order(StringComparer.Ordinal), listedKeys.Order(StringComparer.Ordinal));

            await store.DeleteAsync(simpleKey);
            await store.DeleteAsync(multipartKey);
            Assert.Null(await store.GetMetadataAsync(simpleKey));
            Assert.Null(await store.GetMetadataAsync(multipartKey));
            var remaining = await store.ListAsync(prefix);
            Assert.Empty(remaining.Objects);
        }
        finally
        {
            await TryDeleteAsync(store, simpleKey);
            await TryDeleteAsync(store, multipartKey);
            Directory.Delete(directory, recursive: true);
        }
    }

    private static StorageOptions ReadOptions(string provider)
    {
        var prefix = $"MERLAIN_S3_CONTRACT_{provider}_";
        var endpoint = Environment.GetEnvironmentVariable($"{prefix}ENDPOINT");
        var accessKey = Environment.GetEnvironmentVariable($"{prefix}ACCESS_KEY");
        var secretKey = Environment.GetEnvironmentVariable($"{prefix}SECRET_KEY");
        if (string.IsNullOrWhiteSpace(endpoint)
            || string.IsNullOrWhiteSpace(accessKey)
            || string.IsNullOrWhiteSpace(secretKey))
        {
            throw new InvalidOperationException($"The {provider} S3 contract requires endpoint and credentials.");
        }

        var forcePathStyle = Environment.GetEnvironmentVariable($"{prefix}FORCE_PATH_STYLE");
        return new StorageOptions
        {
            Endpoint = endpoint,
            Region = Environment.GetEnvironmentVariable($"{prefix}REGION") ?? "garage",
            Bucket = Environment.GetEnvironmentVariable($"{prefix}BUCKET") ?? "merlain",
            AccessKey = accessKey,
            SecretKey = secretKey,
            ForcePathStyle = !bool.TryParse(forcePathStyle, out var parsed) || parsed,
        };
    }

    private static async Task TryDeleteAsync(IBookFileStore store, string key)
    {
        try
        {
            await store.DeleteAsync(key);
        }
        catch (AmazonS3Exception)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class S3ProviderFactAttribute : FactAttribute
    {
        public S3ProviderFactAttribute(string provider)
        {
            var prefix = $"MERLAIN_S3_CONTRACT_{provider}_";
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable($"{prefix}ENDPOINT"))
                || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable($"{prefix}ACCESS_KEY"))
                || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable($"{prefix}SECRET_KEY")))
            {
                Skip = $"Configure {prefix}ENDPOINT, {prefix}ACCESS_KEY, and {prefix}SECRET_KEY to run the {provider} S3 contract.";
            }
        }
    }
}
