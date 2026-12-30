using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Books;

/// <summary>Metadata returned for a stored object.</summary>
public sealed record BookFileMetadata(long ContentLength, string? ContentType, string? ETag, DateTime? LastModified);

/// <summary>Summary of one object returned by an S3 listing.</summary>
public sealed record BookFileEntry(string Key, long? Size, string? ETag, DateTime? LastModified);

/// <summary>A page of S3 objects and the continuation state for the next page.</summary>
public sealed record BookFilePage(IReadOnlyList<BookFileEntry> Objects, bool IsTruncated, string? ContinuationToken);

/// <summary>Stores original files using the configured S3-compatible service.</summary>
public interface IBookFileStore
{
    /// <summary>Writes a file using a single S3 PutObject request.</summary>
    Task SaveAsync(string key, string filePath, CancellationToken ct = default);

    /// <summary>Writes a file using the S3 multipart upload protocol.</summary>
    Task SaveMultipartAsync(string key, string filePath, CancellationToken ct = default);

    /// <summary>Downloads an entire object to a file.</summary>
    Task DownloadAsync(string key, string destinationPath, CancellationToken ct = default);

    /// <summary>Downloads an inclusive byte range from an object to a file.</summary>
    Task DownloadRangeAsync(string key, long start, long end, string destinationPath, CancellationToken ct = default);

    /// <summary>Gets object metadata, or null when the object does not exist.</summary>
    Task<BookFileMetadata?> GetMetadataAsync(string key, CancellationToken ct = default);

    /// <summary>Checks whether the configured bucket exists.</summary>
    Task<bool> BucketExistsAsync(CancellationToken ct = default);

    /// <summary>Deletes an object from the configured bucket.</summary>
    Task DeleteAsync(string key, CancellationToken ct = default);

    /// <summary>Lists one page of objects in the configured bucket.</summary>
    Task<BookFilePage> ListAsync(
        string? prefix = null,
        string? continuationToken = null,
        int maxKeys = 1000,
        CancellationToken ct = default);
}

/// <summary>S3-compatible storage: Garage by default, or any existing S3 service (ADR 0001).</summary>
public sealed class S3BookFileStore : IBookFileStore, IDisposable
{
    private const int MultipartPartSize = 8 * 1024 * 1024;
    private const string PdfContentType = "application/pdf";

    private readonly AmazonS3Client _client;
    private readonly string _bucket;
    private readonly SemaphoreSlim _bucketLock = new(1, 1);
    private volatile bool _bucketChecked;

    /// <summary>Creates a storage adapter from the configured S3 endpoint and credentials.</summary>
    public S3BookFileStore(IOptions<StorageOptions> options)
    {
        var value = options.Value;
        _bucket = value.Bucket;
        _client = new AmazonS3Client(
            new BasicAWSCredentials(value.AccessKey, value.SecretKey),
            new AmazonS3Config
            {
                ServiceURL = value.Endpoint,
                ForcePathStyle = value.ForcePathStyle,
                AuthenticationRegion = value.Region,
                // Self-hosted S3 services do not all accept the newer default checksums.
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            });
    }

    /// <inheritdoc />
    public async Task SaveAsync(string key, string filePath, CancellationToken ct = default)
    {
        await EnsureBucketAsync(ct);
        await _client.PutObjectAsync(
            new PutObjectRequest { BucketName = _bucket, Key = key, FilePath = filePath, ContentType = PdfContentType },
            ct);
    }

    /// <inheritdoc />
    public async Task SaveMultipartAsync(string key, string filePath, CancellationToken ct = default)
    {
        var file = new FileInfo(filePath);
        if (file.Length == 0)
        {
            await SaveAsync(key, filePath, ct);
            return;
        }

        await EnsureBucketAsync(ct);
        var initiated = await _client.InitiateMultipartUploadAsync(
            new InitiateMultipartUploadRequest { BucketName = _bucket, Key = key, ContentType = PdfContentType },
            ct);
        var completed = false;
        try
        {
            var partEtags = new List<PartETag>();
            await using var input = File.OpenRead(filePath);
            var partNumber = 1;
            while (input.Position < input.Length)
            {
                var partLength = (int)Math.Min(MultipartPartSize, input.Length - input.Position);
                var buffer = new byte[partLength];
                await input.ReadExactlyAsync(buffer.AsMemory(), ct);
                using var partStream = new MemoryStream(buffer, writable: false);
                var uploaded = await _client.UploadPartAsync(
                    new UploadPartRequest
                    {
                        BucketName = _bucket,
                        Key = key,
                        UploadId = initiated.UploadId,
                        PartNumber = partNumber,
                        PartSize = partLength,
                        InputStream = partStream,
                    },
                    ct);
                partEtags.Add(new PartETag(partNumber, uploaded.ETag));
                partNumber++;
            }

            await _client.CompleteMultipartUploadAsync(
                new CompleteMultipartUploadRequest
                {
                    BucketName = _bucket,
                    Key = key,
                    UploadId = initiated.UploadId,
                    PartETags = partEtags,
                },
                ct);
            completed = true;
        }
        finally
        {
            if (!completed)
            {
                try
                {
                    await _client.AbortMultipartUploadAsync(
                        new AbortMultipartUploadRequest
                        {
                            BucketName = _bucket,
                            Key = key,
                            UploadId = initiated.UploadId,
                        },
                        CancellationToken.None);
                }
                catch (AmazonS3Exception)
                {
                }
            }
        }
    }

    /// <inheritdoc />
    public async Task DownloadAsync(string key, string destinationPath, CancellationToken ct = default)
    {
        using var response = await _client.GetObjectAsync(_bucket, key, ct);
        await response.WriteResponseStreamToFileAsync(destinationPath, append: false, ct);
    }

    /// <inheritdoc />
    public async Task DownloadRangeAsync(
        string key,
        long start,
        long end,
        string destinationPath,
        CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfLessThan(end, start);

        using var response = await _client.GetObjectAsync(
            new GetObjectRequest
            {
                BucketName = _bucket,
                Key = key,
                ByteRange = new ByteRange(start, end),
            },
            ct);
        await response.WriteResponseStreamToFileAsync(destinationPath, append: false, ct);
    }

    /// <inheritdoc />
    public async Task<BookFileMetadata?> GetMetadataAsync(string key, CancellationToken ct = default)
    {
        try
        {
            var response = await _client.GetObjectMetadataAsync(_bucket, key, ct);
            return new BookFileMetadata(
                response.Headers.ContentLength,
                response.Headers.ContentType,
                response.ETag,
                response.LastModified);
        }
        catch (AmazonS3Exception ex) when (IsMissing(ex, "NoSuchKey"))
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<bool> BucketExistsAsync(CancellationToken ct = default)
    {
        try
        {
            await _client.HeadBucketAsync(new HeadBucketRequest { BucketName = _bucket }, ct);
            return true;
        }
        catch (AmazonS3Exception ex) when (IsMissing(ex, "NoSuchBucket"))
        {
            return false;
        }
    }

    /// <inheritdoc />
    public Task DeleteAsync(string key, CancellationToken ct = default) =>
        _client.DeleteObjectAsync(_bucket, key, ct);

    /// <inheritdoc />
    public async Task<BookFilePage> ListAsync(
        string? prefix = null,
        string? continuationToken = null,
        int maxKeys = 1000,
        CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxKeys, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxKeys, 1000);

        var response = await _client.ListObjectsV2Async(
            new ListObjectsV2Request
            {
                BucketName = _bucket,
                Prefix = prefix,
                ContinuationToken = continuationToken,
                MaxKeys = maxKeys,
            },
            ct);
        var objects = (response.S3Objects ?? [])
            .Select(item => new BookFileEntry(item.Key, item.Size, item.ETag, item.LastModified))
            .ToArray();
        return new BookFilePage(objects, response.IsTruncated ?? false, response.NextContinuationToken);
    }

    /// <summary>Releases the S3 client and its bucket-initialization gate.</summary>
    public void Dispose()
    {
        _client.Dispose();
        _bucketLock.Dispose();
    }

    private async Task EnsureBucketAsync(CancellationToken ct)
    {
        if (_bucketChecked)
        {
            return;
        }

        await _bucketLock.WaitAsync(ct);
        try
        {
            if (_bucketChecked)
            {
                return;
            }

            if (!await BucketExistsAsync(ct))
            {
                await _client.PutBucketAsync(_bucket, ct);
            }

            _bucketChecked = true;
        }
        finally
        {
            _bucketLock.Release();
        }
    }

    private static bool IsMissing(AmazonS3Exception exception, string errorCode) =>
        exception.StatusCode == System.Net.HttpStatusCode.NotFound
        || exception.ErrorCode is "NotFound" or "404"
        || exception.ErrorCode == errorCode;
}
