using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Books;

/// <summary>Stores the original PDF files.</summary>
public interface IBookFileStore
{
    Task SaveAsync(string key, string filePath, CancellationToken ct = default);
    Task DownloadAsync(string key, string destinationPath, CancellationToken ct = default);
}

/// <summary>S3-compatible storage: Garage by default, or any existing S3 service (ADR 0001).</summary>
public sealed class S3BookFileStore : IBookFileStore, IDisposable
{
    private readonly AmazonS3Client _client;
    private readonly string _bucket;
    private volatile bool _bucketChecked;

    public S3BookFileStore(IOptions<StorageOptions> options)
    {
        var value = options.Value;
        _bucket = value.Bucket;
        _client = new AmazonS3Client(
            new BasicAWSCredentials(value.AccessKey, value.SecretKey),
            new AmazonS3Config
            {
                ServiceURL = value.Endpoint,
                ForcePathStyle = true,
                AuthenticationRegion = value.Region,
                // Self-hosted S3 services do not all accept the newer default checksums.
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            });
    }

    public async Task SaveAsync(string key, string filePath, CancellationToken ct = default)
    {
        await EnsureBucketAsync(ct);
        await _client.PutObjectAsync(
            new PutObjectRequest { BucketName = _bucket, Key = key, FilePath = filePath, ContentType = "application/pdf" },
            ct);
    }

    public async Task DownloadAsync(string key, string destinationPath, CancellationToken ct = default)
    {
        using var response = await _client.GetObjectAsync(_bucket, key, ct);
        await response.WriteResponseStreamToFileAsync(destinationPath, append: false, ct);
    }

    public void Dispose() => _client.Dispose();

    private async Task EnsureBucketAsync(CancellationToken ct)
    {
        if (_bucketChecked)
        {
            return;
        }

        try
        {
            await _client.ListObjectsV2Async(new ListObjectsV2Request { BucketName = _bucket, MaxKeys = 1 }, ct);
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode == "NoSuchBucket")
        {
            await _client.PutBucketAsync(_bucket, ct);
        }

        _bucketChecked = true;
    }
}
