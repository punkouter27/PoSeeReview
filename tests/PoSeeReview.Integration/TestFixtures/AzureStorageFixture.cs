using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Xunit;

namespace PoSeeReview.Integration.TestFixtures;

/// <summary>
/// Test fixture backed by real Azure Table &amp; Blob Storage with isolated per-run table and
/// container names that are cleaned up automatically in <see cref="DisposeAsync"/>.
/// Azurite and local emulators are never used.
/// </summary>
public sealed class AzureStorageFixture : IAsyncLifetime
{
    private readonly string _prefix = $"Test{Guid.NewGuid().ToString("N")[..8]}";
    private readonly HashSet<string> _createdTables = new(StringComparer.OrdinalIgnoreCase);
    private bool _containerCreated;

    public TableServiceClient TableServiceClient { get; private set; } = null!;
    public BlobServiceClient BlobServiceClient { get; private set; } = null!;
    public string TestContainerName => $"{_prefix.ToLowerInvariant()}-comics";

    public string TableName(string suffix) => $"{_prefix}{suffix}";

    public Task InitializeAsync()
    {
        if (AzureStorageAvailability.Target is not { } target)
        {
            return Task.CompletedTask;
        }

        TableServiceClient = target.CreateTableServiceClient();
        BlobServiceClient = target.CreateBlobServiceClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (TableServiceClient is not null)
        {
            foreach (var tableName in _createdTables)
            {
                try
                {
                    await TableServiceClient.DeleteTableAsync(tableName);
                }
                catch
                {
                    // Best-effort cleanup of ephemeral test tables.
                }
            }
        }

        if (_containerCreated && BlobServiceClient is not null)
        {
            try
            {
                await BlobServiceClient.GetBlobContainerClient(TestContainerName).DeleteIfExistsAsync();
            }
            catch
            {
                // Best-effort cleanup of ephemeral test blob container.
            }
        }
    }

    public async Task<TableClient> CreateTestTableAsync(string tableName)
    {
        _createdTables.Add(tableName);
        var tableClient = TableServiceClient.GetTableClient(tableName);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await tableClient.CreateIfNotExistsAsync(cts.Token);
        return tableClient;
    }

    public async Task<BlobContainerClient> CreateTestContainerAsync()
    {
        var container = BlobServiceClient.GetBlobContainerClient(TestContainerName);
        await container.CreateIfNotExistsAsync();
        _containerCreated = true;
        return container;
    }

    public async Task ClearTableAsync(string tableName)
    {
        var tableClient = await CreateTestTableAsync(tableName);
        await foreach (var entity in tableClient.QueryAsync<TableEntity>())
        {
            await tableClient.DeleteEntityAsync(entity.PartitionKey, entity.RowKey);
        }
    }
}
