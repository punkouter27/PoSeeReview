# AGENTS.md — PoSeeReview

PoSeeReview is a .NET 10 Blazor WebAssembly + ASP.NET Core BFF app (Profile 1) that turns unusual Google Maps reviews into comic strips.

## Core Rules

1. **Repo autonomy**: This repo owns every file in it. Zero cross-repo code references; no UNITE contracts or brain files.
2. **Shared Azure resources**: Shared infrastructure (Key Vault `kv-poshared2`, Application Insights `poappideinsights8f9c9a4e`, shared AI Services) lives in resource group `PoShared`. App resources live in `PoSeeReview`.
3. **Real Azure Storage only**: Use real Azure Table & Blob Storage (`stposeereview2` via `DefaultAzureCredential` or real connection strings) locally and in Azure. Never use Azurite or local storage emulators; startup explicitly refuses emulator settings.
4. **UI & Auth**: Use `Radzen.Blazor` components only (`css/radzen.css` loaded first in `@layer vendor`), except native `<audio>` in `AudioComic.razor`. Keep the shell responsive at `390px`: title top-left, email top-right, `vYYMMDD` bottom-right (in-flow on mobile). Production `/login` renders only the title and one Microsoft Entra sign-in button.
5. **Diagnostics**: `/diag` and `/api/diag` must probe every configured service live.
6. **Quality & Git**: Work on `master` only; never push unless asked. `TreatWarningsAsErrors` and `Nullable` enabled globally. Test caps: Unit `<= 100`, Integration `<= 50`, E2EAPI `<= 25`, E2EUI `<= 25` (`node scripts/check-test-quota.mjs`).
7. **Agent rules**: Only run tests related to recently changed functionality — never run ALL tests. Always ask 3 follow-up questions on the work just done. Any answer over 100 words must include a simple TL;DR of 20 words or less.

## Verification & Docs

- Commands: `dotnet run --project src/PoSeeReview.Api` (restart after API changes), `dotnet format PoSeeReview.slnx --verify-no-changes`, `dotnet build PoSeeReview.slnx -c Release`, `dotnet test --filter <changed>`, `node scripts/check-test-quota.mjs`.
- Docs: [docs/AGENTS_REFERENCE.md](docs/AGENTS_REFERENCE.md) · [docs/development.md](docs/development.md) · [README.md](README.md) · [infra/README.md](infra/README.md).
