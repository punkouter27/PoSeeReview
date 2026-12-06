using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PoSeeReview.Api.Storage;
using PoSeeReview.Integration.TestFixtures;
using Xunit;

namespace PoSeeReview.Integration.Storage;

[Trait("Tier", "Integration")]
[Trait("Domain", "Storage")]
[Trait("Suite", "CriticalPath")]
public class BlobStorageTests : IClassFixture<AzureStorageFixture>
{
    private readonly AzureStorageFixture _fixture;

    public BlobStorageTests(AzureStorageFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>
    /// Verifies BlobStorageService against real Azure Blob Storage using an isolated test
    /// container: upload, SAS URL resolution, existence check, overwrite in place (remastering),
    /// stream read, and delete.
    /// </summary>
    [AzureStorageFact]
    public async Task BlobStorageService_ResolvesBlobSasUrl_ForReadOverwriteExistsAndDelete()
    {
        await _fixture.CreateTestContainerAsync();
        var service = new BlobStorageService(
            _fixture.BlobServiceClient,
            Options.Create(new AzureStorageOptions { ComicsContainerName = _fixture.TestContainerName }),
            NullLogger<BlobStorageService>.Instance);
        var comicId = $"test-comic-{Guid.NewGuid()}";

        var url = await service.UploadComicImageAsync(comicId, PngBytes(1024));
        Assert.StartsWith("https://", url);
        Assert.True(await service.BlobExistsAsync(url));

        var redrawn = PngBytes(2048);
        url = await service.UploadComicImageAsync(comicId, redrawn);
        Assert.Equal(redrawn, await ReadAsync(service, url));

        await service.DeleteBlobAsync(url);
        Assert.False(await service.BlobExistsAsync(url));
    }

    private static async Task<byte[]> ReadAsync(BlobStorageService service, string url)
    {
        await using var stream = await service.OpenComicImageStreamAsync(url);
        Assert.NotNull(stream);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        return buffer.ToArray();
    }

    /// <summary>A PNG signature and random bytes: enough for the service to name it <c>.png</c>.</summary>
    private static byte[] PngBytes(int size)
    {
        var bytes = new byte[size];
        Random.Shared.NextBytes(bytes);
        byte[] signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        signature.CopyTo(bytes, 0);
        return bytes;
    }
}
