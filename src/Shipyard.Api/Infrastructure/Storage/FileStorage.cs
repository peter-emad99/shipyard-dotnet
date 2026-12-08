using System.Collections.Concurrent;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace Shipyard.Api.Infrastructure.Storage;

/// <summary>Two logical disks, like Laravel's "local" (private) and "public" disks.</summary>
public enum StorageDisk
{
    Private,
    Public,
}

/// <summary>A tiny storage abstraction (Laravel: the Storage facade). Paths are keys like "attachments/12/abc.txt".</summary>
public interface IFileStorage
{
    Task PutAsync(StorageDisk disk, string path, Stream content, string contentType, CancellationToken cancellationToken = default);

    Task<byte[]> GetAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default);

    Task DeleteAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default);
}

public sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>"local" (files under <see cref="Root"/>), "s3" (S3 or MinIO) or "memory" (tests).</summary>
    public string Driver { get; set; } = "local";

    /// <summary>Folder for the local driver, relative to the content root.</summary>
    public string Root { get; set; } = "storage";

    public string ServiceUrl { get; set; } = "http://localhost:9000";

    public string AccessKey { get; set; } = "minioadmin";

    public string SecretKey { get; set; } = "minioadmin";

    public string PrivateBucket { get; set; } = "shipyard-private";

    public string PublicBucket { get; set; } = "shipyard-public";
}

public sealed class S3FileStorage(IAmazonS3 s3, IOptions<StorageOptions> options) : IFileStorage
{
    private readonly ConcurrentDictionary<string, bool> _ensured = new();

    public async Task PutAsync(StorageDisk disk, string path, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        var bucket = await EnsureBucketAsync(disk, cancellationToken);
        await s3.PutObjectAsync(new PutObjectRequest
        {
            BucketName = bucket,
            Key = path,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false,
        }, cancellationToken);
    }

    public async Task<byte[]> GetAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default)
    {
        await using var stream = await OpenReadAsync(disk, path, cancellationToken)
            ?? throw new FileNotFoundException($"{disk}:{path} does not exist.");
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    public async Task<Stream?> OpenReadAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await s3.GetObjectAsync(Bucket(disk), path, cancellationToken);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task DeleteAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default) =>
        await s3.DeleteObjectAsync(Bucket(disk), path, cancellationToken);

    private string Bucket(StorageDisk disk) => disk == StorageDisk.Public ? options.Value.PublicBucket : options.Value.PrivateBucket;

    private async Task<string> EnsureBucketAsync(StorageDisk disk, CancellationToken cancellationToken)
    {
        var bucket = Bucket(disk);
        if (_ensured.ContainsKey(bucket))
        {
            return bucket;
        }

        try
        {
            await s3.PutBucketAsync(bucket, cancellationToken);
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode is "BucketAlreadyOwnedByYou" or "BucketAlreadyExists")
        {
        }

        _ensured[bucket] = true;
        return bucket;
    }
}

/// <summary>In-memory disk for tests (Laravel: Storage::fake()).</summary>
public sealed class InMemoryFileStorage : IFileStorage
{
    private readonly ConcurrentDictionary<string, byte[]> _files = new();

    public IReadOnlyCollection<string> Paths => _files.Keys.ToList();

    public void Clear() => _files.Clear();

    public async Task PutAsync(StorageDisk disk, string path, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        _files[Key(disk, path)] = buffer.ToArray();
    }

    public Task<byte[]> GetAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default) =>
        _files.TryGetValue(Key(disk, path), out var bytes)
            ? Task.FromResult(bytes)
            : throw new FileNotFoundException($"{disk}:{path} does not exist.");

    public Task<Stream?> OpenReadAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream?>(_files.TryGetValue(Key(disk, path), out var bytes) ? new MemoryStream(bytes) : null);

    public Task DeleteAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default)
    {
        _files.TryRemove(Key(disk, path), out _);
        return Task.CompletedTask;
    }

    public bool Exists(StorageDisk disk, string path) => _files.ContainsKey(Key(disk, path));

    private static string Key(StorageDisk disk, string path) => $"{disk}:{path}";
}

/// <summary>
/// Files on the local disk under Storage:Root (Laravel: the "local" and "public" disks in storage/app).
/// The development default; set Storage:Driver to "s3" to use S3 or any S3-compatible store.
/// </summary>
public sealed class LocalFileStorage(IOptions<StorageOptions> options, IHostEnvironment environment) : IFileStorage
{
    private string Root => Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.Root));

    public async Task PutAsync(StorageDisk disk, string path, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        var file = Resolve(disk, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await using var target = File.Create(file);
        await content.CopyToAsync(target, cancellationToken);
    }

    public async Task<byte[]> GetAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default)
    {
        var file = Resolve(disk, path);
        return File.Exists(file)
            ? await File.ReadAllBytesAsync(file, cancellationToken)
            : throw new FileNotFoundException($"{disk}:{path} does not exist.");
    }

    public Task<Stream?> OpenReadAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default)
    {
        var file = Resolve(disk, path);
        return Task.FromResult<Stream?>(File.Exists(file) ? File.OpenRead(file) : null);
    }

    public Task DeleteAsync(StorageDisk disk, string path, CancellationToken cancellationToken = default)
    {
        File.Delete(Resolve(disk, path));
        return Task.CompletedTask;
    }

    /// <summary>Maps a key to a file inside the disk's folder and refuses anything that escapes it ("../").</summary>
    private string Resolve(StorageDisk disk, string path)
    {
        var folder = Path.Combine(Root, disk == StorageDisk.Public ? "public" : "private");
        var full = Path.GetFullPath(Path.Combine(folder, path));
        if (!full.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Invalid storage path '{path}'.", nameof(path));
        }

        return full;
    }
}
