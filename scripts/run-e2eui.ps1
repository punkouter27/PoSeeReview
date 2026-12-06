# Runs the browser tier (E2EUI) against the TRIMMED RELEASE publish - the same build that deploys -
# so a trimming or publish-only fault shows up here, not in production.
#
#   pwsh scripts/run-e2eui.ps1 [-Port 7318] [-Filter <xunit filter>] [-Headed]
#
# 1. dotnet publish -c Release (client baked as "Test", so the guest sign-in exists; same trimming)
# 2. the published app (ASPNETCORE_ENVIRONMENT=Test, UseMockData=true, real Azure Storage via
#    AzureStorage__TableEndpoint/BlobEndpoint + DefaultAzureCredential or connection string)
# 3. dotnet test tests/PoSeeReview.E2EUI against it, then stops what it started.
param(
    [int] $Port = 7318,
    [string] $Filter = '',
    [switch] $Headed
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$publish = Join-Path ([IO.Path]::GetTempPath()) "poseereview-e2eui-$Port"
$baseUrl = "http://localhost:$Port"
$app = $null

try {
    Write-Host "Publishing the Release build to $publish"
    if (Test-Path $publish) { Remove-Item -Recurse -Force $publish }
    dotnet publish (Join-Path $root 'src/PoSeeReview.Api/PoSeeReview.Api.csproj') -c Release -o $publish `
        -p:WasmApplicationEnvironmentName=Test --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

    $env:ASPNETCORE_ENVIRONMENT = 'Test'
    $env:ASPNETCORE_URLS = $baseUrl
    $env:UseMockData = 'true'
    $env:KeyVault__Uri = ''
    if (-not $env:AzureStorage__TableEndpoint -and -not $env:ConnectionStrings__AzureTableStorage) {
        $env:AzureStorage__TableEndpoint = 'https://stposeereview2.table.core.windows.net/'
    }
    if (-not $env:AzureStorage__BlobEndpoint -and -not $env:ConnectionStrings__AzureBlobStorage) {
        $env:AzureStorage__BlobEndpoint = 'https://stposeereview2.blob.core.windows.net/'
    }
    $app = Start-Process dotnet -ArgumentList (Join-Path $publish 'PoSeeReview.Api.dll') -WorkingDirectory $publish `
        -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $publish 'app.out.log') -RedirectStandardError (Join-Path $publish 'app.err.log')

    $up = $false
    foreach ($i in 1..60) {
        try { if ((Invoke-WebRequest "$baseUrl/health/live" -UseBasicParsing -TimeoutSec 2).StatusCode -eq 200) { $up = $true; break } } catch { }
        Start-Sleep -Seconds 1
    }
    if (-not $up) { throw "The published app did not answer on $baseUrl (see $publish/app.*.log)" }
    Write-Host "Published app is up on $baseUrl"

    $env:E2E_BASE_URL = $baseUrl
    if ($Headed) { $env:HEADED = '1' }
    $testArgs = @('test', (Join-Path $root 'tests/PoSeeReview.E2EUI'), '-c', 'Release', '--nologo')
    if ($Filter) { $testArgs += @('--filter', $Filter) }
    dotnet @testArgs
    $code = $LASTEXITCODE
}
finally {
    if ($app -and -not $app.HasExited) { Stop-Process -Id $app.Id -Force }
    foreach ($name in 'ASPNETCORE_ENVIRONMENT', 'ASPNETCORE_URLS', 'UseMockData', 'KeyVault__Uri', 'E2E_BASE_URL', 'HEADED') {
        Remove-Item "Env:$name" -ErrorAction SilentlyContinue
    }
}
exit $code
