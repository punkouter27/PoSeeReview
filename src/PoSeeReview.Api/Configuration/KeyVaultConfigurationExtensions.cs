using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using Serilog;

namespace PoSeeReview.Api.Configuration;

internal static class KeyVaultConfigurationExtensions
{
    internal static void ConfigureAzureKeyVault(this WebApplicationBuilder builder, bool isTestMode)
    {
        if (isTestMode)
        {
            return;
        }

        try
        {
            // Key Vault URL from environment variable or configuration
            var keyVaultUrl = builder.Configuration["KeyVault:Uri"]
                ?? Environment.GetEnvironmentVariable("KeyVault__Uri");

            if (string.IsNullOrEmpty(keyVaultUrl))
            {
                Log.Warning("KeyVault:Endpoint not configured. Secrets must be provided via environment variables.");
                return;
            }

            Log.Information("Connecting to Azure Key Vault: {KeyVaultUrl}", keyVaultUrl);

            // When running locally, skip the managed-identity IMDS probe to avoid a
            // ~12-second timeout before falling through to AzureCliCredential.
            var isRunningInAzure = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("IDENTITY_ENDPOINT"))
                || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME"));

            var credentialOptions = new DefaultAzureCredentialOptions
            {
                ExcludeManagedIdentityCredential = !isRunningInAzure,
            };

            var credential = new DefaultAzureCredential(credentialOptions);
            var secretClient = new SecretClient(new Uri(keyVaultUrl), credential);

            // Single-pass filtered loading (PoSeeReview--* plus ApplicationInsights--ConnectionString)
            // so startup makes one Key Vault list call instead of two and skips unrelated shared secrets.
            builder.Configuration.AddAzureKeyVault(secretClient, new PoSeeReviewKeyVaultSecretManager());
            // /diag lists one secret name through this same client: a live check, not a config read.
            builder.Services.AddSingleton(new PoSeeReview.Api.Features.Diagnostics.KeyVaultSource(secretClient));
            Log.Information("Key Vault: PoSeeReview secrets registered");
        }
        catch (Exception ex)
        {
            // Keep startup resilient if Key Vault is unavailable.
            Log.Warning(ex, "Failed to configure Azure Key Vault. Falling back to environment variables and app settings.");
        }
    }
}

/// <summary>
/// Single-pass secret manager for <c>kv-poshared2</c>: loads enabled <c>PoSeeReview--*</c> secrets
/// (prefix stripped) and the shared <c>ApplicationInsights--ConnectionString</c> secret.
/// </summary>
internal sealed class PoSeeReviewKeyVaultSecretManager : KeyVaultSecretManager
{
    private const string AppPrefix = "PoSeeReview--";
    private const string AppInsightsSecret = "ApplicationInsights--ConnectionString";

    public override bool Load(SecretProperties secret) =>
        (secret.Enabled ?? true)
        && (secret.Name.StartsWith(AppPrefix, StringComparison.OrdinalIgnoreCase)
            || secret.Name.Equals(AppInsightsSecret, StringComparison.OrdinalIgnoreCase));

    public override string GetKey(KeyVaultSecret secret)
    {
        var name = secret.Name.StartsWith(AppPrefix, StringComparison.OrdinalIgnoreCase)
            ? secret.Name[AppPrefix.Length..]
            : secret.Name;
        return name.Replace("--", ":");
    }
}
