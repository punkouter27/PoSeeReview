using Azure.Data.Tables;
using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using PoSeeReview.Api.Features.Comics;
using PoSeeReview.Api.Features.Restaurants;
using PoSeeReview.Api.Testing;
using PoSeeReview.Shared.Contracts;
using PoSeeReview.Shared.Enums;
using PoSeeReview.Shared.Ids;

namespace PoSeeReview.E2EAPI;

/// <summary>
/// Custom WebApplicationFactory backed by real Azure Table &amp; Blob Storage with isolated
/// per-run table and container names cleaned up in <see cref="DisposeAsync"/>.
/// Azurite and local storage emulators are forbidden; AI/Maps stay mocked.
/// </summary>
public class CustomWebApplicationFactory<TProgram> : WebApplicationFactory<TProgram>, IAsyncLifetime
    where TProgram : class
{
    private readonly string _tablePrefix = $"Test{Guid.NewGuid().ToString("N")[..8]}";
    private string ContainerName => $"{_tablePrefix.ToLowerInvariant()}-comics";

    private string[] AllTableNames =>
    [
        $"{_tablePrefix}Comics",
        $"{_tablePrefix}Restaurants",
        $"{_tablePrefix}Leaderboard",
        $"{_tablePrefix}Reports",
        $"{_tablePrefix}HallOfFame",
        $"{_tablePrefix}Budget",
        $"{_tablePrefix}ShareLinks",
        $"{_tablePrefix}Moderation",
        $"{_tablePrefix}Analyses"
    ];

    public CustomWebApplicationFactory()
    {
        Environment.SetEnvironmentVariable("DISABLE_SERILOG", "true");
        Environment.SetEnvironmentVariable("DISABLE_USER_AGENT_VALIDATION", "true");
        Environment.SetEnvironmentVariable("AzureOpenAI__Endpoint", "https://test.openai.azure.com/");
        Environment.SetEnvironmentVariable("AzureOpenAI__ApiKey", "test-key-12345678901234567890AB");
        Environment.SetEnvironmentVariable("AzureOpenAI__DeploymentName", "gpt-5.4-nano");
        Environment.SetEnvironmentVariable("AzureOpenAI__DalleDeploymentName", "");
    }

    public Task InitializeAsync()
    {
        if (AzureStorageAvailability.Target is not { } target)
        {
            return Task.CompletedTask;
        }

        if (!string.IsNullOrEmpty(target.TableEndpoint))
        {
            Environment.SetEnvironmentVariable("AzureStorage__TableEndpoint", target.TableEndpoint);
            Environment.SetEnvironmentVariable("AzureStorage__BlobEndpoint", target.BlobEndpoint);
        }
        else
        {
            Environment.SetEnvironmentVariable("ConnectionStrings__AzureTableStorage", target.TableConnectionString);
            Environment.SetEnvironmentVariable("ConnectionStrings__AzureBlobStorage", target.BlobConnectionString);
        }

        return Task.CompletedTask;
    }

    public new async Task DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            if (AzureStorageAvailability.Target is { } target)
            {
                var tableClient = !string.IsNullOrEmpty(target.TableEndpoint)
                    ? new TableServiceClient(new Uri(target.TableEndpoint), new DefaultAzureCredential())
                    : new TableServiceClient(target.TableConnectionString!);
                foreach (var table in AllTableNames)
                {
                    try { await tableClient.DeleteTableAsync(table); } catch { }
                }

                try
                {
                    var blobClient = !string.IsNullOrEmpty(target.BlobEndpoint)
                        ? new BlobServiceClient(new Uri(target.BlobEndpoint), new DefaultAzureCredential())
                        : new BlobServiceClient(target.BlobConnectionString!);
                    await blobClient.GetBlobContainerClient(ContainerName).DeleteIfExistsAsync();
                }
                catch { }
            }
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices((context, services) =>
        {
            var loggerDescriptor = services.FirstOrDefault(d => d.ServiceType == typeof(ILogger<>));
            if (loggerDescriptor != null)
            {
                services.Remove(loggerDescriptor);
            }

            var fakeComics = new FakeComicGenerationService();
            var fakeRestaurants = new FakeRestaurantService();
            services.Replace(ServiceDescriptor.Singleton<IComicGenerationService>(fakeComics));
            services.Replace(ServiceDescriptor.Singleton<IRestaurantService>(fakeRestaurants));
            services.AddSingleton<IMockable>(fakeComics);
            services.AddSingleton<IMockable>(fakeRestaurants);
            services.AddMockedAiBoundaries(context.Configuration);
        });

        builder.ConfigureLogging(logging =>
        {
            logging.ClearProviders();
            logging.AddConsole();
            logging.SetMinimumLevel(LogLevel.Warning);
        });

        builder.UseSetting("ASPNETCORE_URLS", "http://localhost");

        builder.ConfigureAppConfiguration((context, config) =>
        {
            var testConfig = new Dictionary<string, string?>
            {
                ["AzureStorage:ComicsTableName"] = $"{_tablePrefix}Comics",
                ["AzureStorage:RestaurantsTableName"] = $"{_tablePrefix}Restaurants",
                ["AzureStorage:LeaderboardTableName"] = $"{_tablePrefix}Leaderboard",
                ["AzureStorage:ReportsTableName"] = $"{_tablePrefix}Reports",
                ["AzureStorage:HallOfFameTableName"] = $"{_tablePrefix}HallOfFame",
                ["AzureStorage:BudgetTableName"] = $"{_tablePrefix}Budget",
                ["AzureStorage:ShareLinksTableName"] = $"{_tablePrefix}ShareLinks",
                ["AzureStorage:ModerationTableName"] = $"{_tablePrefix}Moderation",
                ["AzureStorage:AnalysesTableName"] = $"{_tablePrefix}Analyses",
                ["AzureStorage:ComicsContainerName"] = ContainerName,
                ["AzureOpenAI:Endpoint"] = "https://test.openai.azure.com/",
                ["AzureOpenAI:ApiKey"] = "test-key-12345",
                ["AzureOpenAI:DeploymentName"] = "test-deployment",
                ["AzureOpenAI:DalleDeploymentName"] = "test-dalle-deployment",
                ["GoogleMaps:ApiKey"] = "test-google-maps-key"
            };

            if (AzureStorageAvailability.Target is { } target)
            {
                if (!string.IsNullOrEmpty(target.TableEndpoint))
                {
                    testConfig["AzureStorage:TableEndpoint"] = target.TableEndpoint;
                    testConfig["AzureStorage:BlobEndpoint"] = target.BlobEndpoint;
                }
                else
                {
                    testConfig["ConnectionStrings:AzureTableStorage"] = target.TableConnectionString;
                    testConfig["ConnectionStrings:AzureBlobStorage"] = target.BlobConnectionString;
                }
            }

            config.AddInMemoryCollection(testConfig);
        });
    }

    private sealed class FakeComicGenerationService : IComicGenerationService, IMockable
    {
        public Task<Comic> GenerateComicAsync(
            PlaceId placeId,
            bool forceRegenerate = false,
            IProgress<ComicGenerationProgress>? progress = null,
            CancellationToken cancellationToken = default)
            => throw new KeyNotFoundException($"Restaurant not found in test environment: {placeId}");

        public Task<Comic?> GetCachedComicAsync(
            PlaceId placeId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<Comic?>(null);
    }

    private sealed class FakeRestaurantService : IRestaurantService, IMockable
    {
        public Task<List<Restaurant>> GetNearbyRestaurantsAsync(
            double latitude,
            double longitude,
            int limit = 10,
            PlaceCategory category = PlaceCategory.Restaurant,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new List<Restaurant>());

        public Task<Restaurant> GetRestaurantByPlaceIdAsync(
            PlaceId placeId,
            CancellationToken cancellationToken = default)
            => throw new KeyNotFoundException($"Restaurant not found in test environment: {placeId}");

        public Task<(double lat, double lon)?> GeocodeLocationAsync(
            string locationQuery,
            CancellationToken cancellationToken = default)
            => Task.FromResult<(double lat, double lon)?>(null);

        [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Interface stub signature")]
        public Task<Restaurant?> GetRestaurantDetailsAsync(
            string placeId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<Restaurant?>(null);
    }
}
