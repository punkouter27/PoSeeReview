using Azure.Data.Tables;
using Azure.Identity;
using Azure.Storage.Blobs;
using PoSeeReview.Api.Configuration;
using Xunit;

namespace PoSeeReview.Integration;

/// <summary>
/// [Fact] for the Integration tier: runs against real Azure Table &amp; Blob Storage (Azurite /
/// local emulators are forbidden) and skips with one clear message when no real Azure Storage
/// endpoint or connection string is configured.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class AzureStorageFactAttribute : FactAttribute
{
    public AzureStorageFactAttribute()
    {
        if (AzureStorageAvailability.SkipReason is { } reason)
        {
            Skip = reason;
        }
    }
}

/// <summary>[Theory] counterpart of <see cref="AzureStorageFactAttribute"/>.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class AzureStorageTheoryAttribute : TheoryAttribute
{
    public AzureStorageTheoryAttribute()
    {
        if (AzureStorageAvailability.SkipReason is { } reason)
        {
            Skip = reason;
        }
    }
}

/// <summary>
/// Resolves real Azure Table &amp; Blob Storage configuration for tests and verifies reachability
/// once per test run. Explicitly refuses any Azurite / local emulator configuration.
/// </summary>
public static class AzureStorageAvailability
{
    private const string MissingConfigMessage =
        "Real Azure Storage is not configured for tests. Set AZURE_STORAGE_TABLE_ENDPOINT + " +
        "AZURE_STORAGE_BLOB_ENDPOINT (with az login / DefaultAzureCredential) or " +
        "AZURE_TABLE_STORAGE_CONNECTION_STRING + AZURE_BLOB_STORAGE_CONNECTION_STRING. " +
        "Azurite and local emulators are forbidden.";

    private static readonly Lazy<(string? SkipReason, StorageTarget? Target)> State = new(Probe);

    public static string? SkipReason => State.Value.SkipReason;
    public static StorageTarget? Target => State.Value.Target;

    public sealed record StorageTarget(
        string? TableEndpoint,
        string? BlobEndpoint,
        string? TableConnectionString,
        string? BlobConnectionString)
    {
        public TableServiceClient CreateTableServiceClient() =>
            !string.IsNullOrEmpty(TableEndpoint)
                ? new TableServiceClient(new Uri(TableEndpoint), new DefaultAzureCredential())
                : new TableServiceClient(TableConnectionString!);

        public BlobServiceClient CreateBlobServiceClient() =>
            !string.IsNullOrEmpty(BlobEndpoint)
                ? new BlobServiceClient(new Uri(BlobEndpoint), new DefaultAzureCredential())
                : new BlobServiceClient(BlobConnectionString!);
    }

    private static string? FirstEnv(params string[] names)
    {
        foreach (var name in names)
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private static (string? SkipReason, StorageTarget? Target) Probe()
    {
        var tableEndpoint = FirstEnv("AZURE_STORAGE_TABLE_ENDPOINT", "AzureStorage__TableEndpoint");
        var blobEndpoint = FirstEnv("AZURE_STORAGE_BLOB_ENDPOINT", "AzureStorage__BlobEndpoint");
        var tableCs = FirstEnv("AZURE_TABLE_STORAGE_CONNECTION_STRING", "ConnectionStrings__AzureTableStorage");
        var blobCs = FirstEnv("AZURE_BLOB_STORAGE_CONNECTION_STRING", "ConnectionStrings__AzureBlobStorage");

        InfrastructureServiceCollectionExtensions.EnsureNotStorageEmulator(tableEndpoint, "AZURE_STORAGE_TABLE_ENDPOINT");
        InfrastructureServiceCollectionExtensions.EnsureNotStorageEmulator(blobEndpoint, "AZURE_STORAGE_BLOB_ENDPOINT");
        InfrastructureServiceCollectionExtensions.EnsureNotStorageEmulator(tableCs, "AZURE_TABLE_STORAGE_CONNECTION_STRING");
        InfrastructureServiceCollectionExtensions.EnsureNotStorageEmulator(blobCs, "AZURE_BLOB_STORAGE_CONNECTION_STRING");

        StorageTarget? target = null;
        if (!string.IsNullOrEmpty(tableEndpoint) && !string.IsNullOrEmpty(blobEndpoint))
        {
            target = new StorageTarget(tableEndpoint, blobEndpoint, null, null);
        }
        else if (!string.IsNullOrEmpty(tableCs) && !string.IsNullOrEmpty(blobCs))
        {
            target = new StorageTarget(null, null, tableCs, blobCs);
        }

        if (target is null)
        {
            return (MissingConfigMessage, null);
        }

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            var client = target.CreateTableServiceClient();
            var pages = client.Query(maxPerPage: 1, cancellationToken: cts.Token).AsPages(pageSizeHint: 1);
            foreach (var _ in pages)
            {
                break;
            }

            return (null, target);
        }
        catch (Exception ex)
        {
            return ($"Real Azure Storage is configured but not reachable ({ex.GetType().Name}). Integration tests skipped.", null);
        }
    }
}
