# PoSeeReview Agent Reference

Detailed standards, verification commands, deliberate deviations, and repo-specific working rules.
For architecture and domain details, see [docs/development.md](development.md) and [README.md](../README.md).

## 1. Web App Standard

This repo owns every file in it. Nothing here is generated from, synced with, or required to stay identical to another repository. Only Azure resources in the `PoShared` resource group may be shared (Key Vault `kv-poshared2`, Application Insights `poappideinsights8f9c9a4e`, shared AI Services).

### Page Shell
- Header `.po-header` (56px, sticky): app title top-left (`.po-header__title`, links to `/`).
- Top-right `.po-header__actions`: signed-in user's email (`.po-header__email`, truncates at `16ch` on phones) — or, when signed out, one **Sign in** button (`po-link-btn filled small`) — followed by the settings gear (`/settings`).
- Version badge `.po-version` (`vYYMMDD`, from `Directory.Build.props` `BuildVersion`): fixed bottom-right on desktop; static in-flow after content on phones (`<= 768px`), lifted above `.po-bottom-nav` via `--po-stamp-lift`.
- Signed out: no header nav, no bottom nav. `/login` (`BareLayout`) renders the header title only, then the app title and ONE "Sign in with Microsoft" button (Development/Test also render a guest button for Playwright tests).
- Colours come from `wwwroot/css/po-tokens.css` (`--po-*`) with `>= 4.5:1` contrast in light and dark mode.

### Components (Radzen)
- `Radzen.Blazor` (pinned in `Directory.Packages.props`) is the sole UI component library. `css/radzen.css` loads first in `index.html` inside `@layer vendor`.
- Use `RadzenButton`, `RadzenTextBox`, `RadzenTextArea`, `RadzenSlider`, `RadzenRadioButtonList`, `RadzenDataGrid`, and `DialogService`; no raw `<button>`, `<input>`, `<select>`, `<textarea>`, or `<dialog>` in `.razor` files.
- Preserve app styling with `ButtonStyle.Base` + `Variant.Text` + `class="sr-plain <app classes>"`. Scoped `.razor.css` rules use `::deep`.
- Allowed native exception: `<audio>` in `AudioComic.razor`.
- Register FluentValidation validators explicitly by type in `Program.cs`.

### Health & `/diag`
- `GET /health/live` (returns `X-Commit`), `GET /health` (readiness), `GET /api/diag` (`DiagReportDto`).
- UI route `/diag` (**System status**): overall banner, then **API**, **Data**, **Services**.
- Every external dependency is probed live (`ServiceProbes.cs`, cached 60s; storage/imaging health checks cached 60s via `CachedHealthCheckService`). Intentionally disabled services report `Off` and do not affect the overall status.

### Storage Policy
- Always use real Azure Table & Blob Storage (`stposeereview2` via `AzureStorage:TableEndpoint` / `AzureStorage:BlobEndpoint` + `DefaultAzureCredential`, or real Azure Storage connection strings).
- Azurite and local storage emulators (`UseDevelopmentStorage=true`, `devstoreaccount1`, `127.0.0.1:10000-10002`, `Testcontainers.Azurite`) are forbidden and explicitly refused at startup.

## 2. Verification & Test Quotas

Tier caps (enforced by `node scripts/check-test-quota.mjs`): Unit `<= 100`, Integration `<= 50`, E2EAPI `<= 25`, E2EUI `<= 25`.

```powershell
dotnet format PoSeeReview.slnx --verify-no-changes
dotnet build PoSeeReview.slnx -c Release
dotnet test tests/PoSeeReview.Unit -c Release
dotnet test tests/PoSeeReview.Integration -c Release
dotnet test tests/PoSeeReview.E2EAPI -c Release
node scripts/check-test-quota.mjs
```

- **Unit**: pure in-memory, runs in CI.
- **Integration / E2EAPI**: run against real Azure Table & Blob Storage with isolated per-run table/container names cleaned up on teardown; skip cleanly when no real Azure Storage credentials are configured.
- **E2EUI**: `pwsh scripts/run-e2eui.ps1` (publishes trimmed Release with `-p:WasmApplicationEnvironmentName=Test`, runs Playwright).

## 3. Working Rules & CI/CD

- **Branching**: `master` only. Never `git push` unless explicitly asked.
- **Concurrent work**: rebase with `git fetch origin && git rebase --autostash origin/master` before commits; stage only files you changed.
- **Warnings as errors**: `TreatWarningsAsErrors` and `Nullable` are enabled globally in `Directory.Build.props`. Fix warnings at the source; never suppress them.
- **Secrets**: non-secret config in `appsettings*.json`; real secrets in shared Key Vault `kv-poshared2` (RG `PoShared`) under `PoSeeReview--`.
- **Deploy**: pushing `master` runs `.github/workflows/deploy.yml` (format, Release build, Unit, Integration, publish, deploy to `app-poseereview2`, verify `/health/live` `X-Commit`). A non-blocking `mobile` job compiles the MAUI Android client.
- **Hosting**: App Service F1 (`asp-PoSeeReview-f1`). Never run test suites against production.
- **Azure access**: keep all RBAC and GitHub OIDC variables scripted in `scripts/ensure-azure-access.ps1`.

## 4. Deliberate Deviations

| Deviation | Why |
|---|---|
| Native `<audio>` in `AudioComic.razor` | Allowed media playback exception |
| Guest sign-in button in Development/Test only | Playwright E2EUI tests need a non-interactive test door; Production renders only "Sign in with Microsoft" |
| Neutral `Off` status pill on `/diag` | Opt-in services switched off intentionally are not faults |
| Static in-flow version stamp on `<= 768px` | Prevents overlapping cards on mobile viewports |
| Live Azure names `app-poseereview2` / `asp-PoSeeReview-f1` | Existing provisioned resources |
