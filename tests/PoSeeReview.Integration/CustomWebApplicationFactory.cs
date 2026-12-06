using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PoSeeReview.Api.Testing;

namespace PoSeeReview.Integration;

/// <summary>
/// Custom WebApplicationFactory backed by real Azure Table &amp; Blob Storage with isolated per-run
/// table and container names that are cleaned up in <see cref="DisposeAsync"/>.
/// Azurite and local storage emulators are forbidden.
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
        SetIfEmpty("DISABLE_SERILOG", "true");
        SetIfEmpty("DISABLE_USER_AGENT_VALIDATION", "true");

        SetIfEmpty("AzureOpenAI__Endpoint", "https://test-openai.openai.azure.com");
        SetIfEmpty("AzureOpenAI__ApiKey", "test-api-key-00000000000000000000000000000000");
        SetIfEmpty("AzureOpenAI__DeploymentName", "gpt-5.4-nano");
        SetIfEmpty("AzureOpenAI__DalleDeploymentName", "");
        SetIfEmpty("GoogleMaps__ApiKey", "test-google-maps-api-key");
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
                var tableClient = target.CreateTableServiceClient();
                foreach (var table in AllTableNames)
                {
                    try { await tableClient.DeleteTableAsync(table); } catch { }
                }

                try
                {
                    var blobClient = target.CreateBlobServiceClient();
                    await blobClient.GetBlobContainerClient(ContainerName).DeleteIfExistsAsync();
                }
                catch { }
            }
        }
    }

    private static void SetIfEmpty(string key, string value)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
            Environment.SetEnvironmentVariable(key, value);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ASPNETCORE_URLS", "http://localhost");
        builder.UseEnvironment("Test");

        builder.ConfigureServices((context, services) =>
        {
            services.AddMockedAiBoundaries(context.Configuration);
        });

        builder.ConfigureLogging(logging =>
        {
            logging.ClearProviders();
            logging.AddConsole();
            logging.SetMinimumLevel(LogLevel.Warning);
        });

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
                ["GoogleMaps:ApiKey"] = "test-google-maps-api-key",
                ["Google:GeminiApiKey"] = "test-gemini-api-key"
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

            if (Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT") is { } openAiEndpoint)
                testConfig["AzureOpenAI:Endpoint"] = openAiEndpoint;

            if (Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY") is { } openAiKey)
                testConfig["AzureOpenAI:ApiKey"] = openAiKey;

            if (Environment.GetEnvironmentVariable("GOOGLE_MAPS_API_KEY") is { } googleMapsKey)
                testConfig["GoogleMaps:ApiKey"] = googleMapsKey;

            config.AddInMemoryCollection(testConfig);
        });
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.Add("X-Fake-User", "integration-test-user");
        client.DefaultRequestHeaders.Add("X-Fake-Roles", "User");
    }
}
