# AGENTS.md — PoSeeReview

PoSeeReview is a .NET 10 Blazor WebAssembly + ASP.NET Core BFF app (Profile 1) that turns unusual Google Maps reviews into comic strips.

## Core Rules

1. **Repo autonomy**: This repo owns every file in it. Zero cross-repo code references; no UNITE contracts or brain files.
2. **Shared Azure resources**: Shared infrastructure (Key Vault `kv-poshared2`, Application Insights `poappideinsights8f9c9a4e`, shared AI Services) lives in resource group `PoShared`. App resources live in `PoSeeReview`.
3. **Real Azure Storage only**: Use real Azure Table & Blob Storage (`stposeereview2` via `DefaultAzureCredential` or real connection strings) locally and in Azure. Never use Azurite or local storage emulators; startup explicitly refuses emulator settings.
4. **UI & Auth**: Use `Radzen.Blazor` components only (`css/radzen.css` loaded first in `@layer vendor`), except native `<audio>` in `AudioComic.razor`. Keep the shell responsive at `390px`: title top-left, email top-right, `vYYMMDD` bottom-right (in-flow on mobile). Production `/login` renders only the title and one Microsoft Entra sign-in button.
5. **Diagnostics**: `/diag` and `/api/diag` must probe every configured service live.
6. **Quality & Git**: Work on `master` only; never push unless asked. `TreatWarningsAsErrors` and `Nullable` enabled globally. Test caps: Unit `<= 100`, Integration `<= 50`, E2EAPI `<= 25`, E2EUI `<= 25` (`node scripts/check-test-quota.mjs`).
7. **Fast loop & agent rules**: Skip tests and `dotnet format` completely after code changes; restart the app (`dotnet run --project src/PoSeeReview.Api`) to review changes. Always ask 3 follow-up questions. Any answer >100 words must include a TL;DR ≤20 words.

## Verification & Docs

- Commands: `dotnet run --project src/PoSeeReview.Api` (fast loop: edit & restart to review), `dotnet build PoSeeReview.slnx -c Release`.
- Docs: [docs/AGENTS_REFERENCE.md](docs/AGENTS_REFERENCE.md) · [docs/development.md](docs/development.md) · [README.md](README.md) · [infra/README.md](infra/README.md).
