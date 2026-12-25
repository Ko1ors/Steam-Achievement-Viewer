# AGENTS.md

Guide for AI coding agents working on Steam Achievement Viewer (SAV) 2.0.

SAV shows a Steam player's achievement progress across their library. Version 2 is a Vue frontend on an ASP.NET Core host, shipped both as a public website and as a Windows desktop app (Electron). Development happens on `master-v2`; `master` holds v1. `README.md` still describes the v1 WPF app, so don't use it as a reference for v2.

## Projects

| Path | Role |
| --- | --- |
| `Sav.Frontend` | Vue 3, TypeScript, Vite, Pinia, PrimeVue 3. Builds into `Sav.WebApp/wwwroot`. |
| `Sav.WebApp` | ASP.NET Core (.NET 8) host: API controllers, background services, Electron.NET shell. |
| `Sav.Common` | Steam clients, sync queue and worker, repositories, DTOs, AutoMapper profile. |
| `Sav.Infrastructure` | EF Core `SteamContext`, entities, SQLite migrations. |
| `Sav.Tests` | xUnit tests. |
| `SteamAchievementViewer` | Legacy v1 WPF app. Leave it alone unless asked. |

References go `WebApp → Common → Infrastructure`. Keep web and Electron code out of `Common`.

## Commands

Run from the repository root unless noted.

```powershell
# Backend
dotnet build Sav.WebApp/Sav.WebApp.csproj
dotnet test Sav.Tests/Sav.Tests.csproj
dotnet test Sav.Tests/Sav.Tests.csproj --filter "FullyQualifiedName~UserEntityRepositoryTests"
dotnet run --project Sav.WebApp --launch-profile http    # http://localhost:5262

# Frontend, from Sav.Frontend
npm ci
npm run dev
npm test
npx vue-tsc --noEmit    # type check only
npm run build           # type check, then build into Sav.WebApp/wwwroot
```

- `dotnet build` and `dotnet test` at the repository root build and test the whole solution.
- `dotnet run` serves whatever is in `wwwroot`. Run `npm run build` first, or use the Vite dev server with `VITE_SERVICE_API_URL=http://localhost:5262` in `Sav.Frontend/.env.local`.
- `npm run build` empties `wwwroot`. Put static files in `Sav.Frontend/public`, never directly in `wwwroot`.
- `npm test` runs only `tests/steamSession.test.mjs`. Add new test files to the script in `package.json`.

## Desktop and web modes

One host runs in two modes. Electron always means `Desktop`; otherwise the `AppMode` setting decides, defaulting to `Web`. `Startup.ConfigureServices` registers different services for each. Check every change against both.

| | Web | Desktop |
| --- | --- | --- |
| Current user | Per request, from the `X-Steam-Id` header | One saved user |
| Settings | Read-only, from host configuration | `%LOCALAPPDATA%\SteamAchievementViewer\settings.json` |
| Steam API key | `Steam:ApiKey` configuration (`Steam__ApiKey` as an environment variable) | Entered in Settings |
| Library refresh | On visit, throttled by `LibraryRefreshService` | Scheduled by `AutoUpdateBackgroundService` |
| `/api/settings` | Returns 404 | Available |

- Web serves many players at once. Never keep the current user, or any one player's data, in a singleton or static field unless it is keyed by Steam ID.
- Background work has no `HttpContext`, so `ICurrentUserService.SteamId` is null there in web mode. Pass the Steam ID explicitly.
- Hosted services and singletons must create a scope to use `ISteamService`, repositories or `SteamContext`.
- Reading a profile must not call Steam or write to the database.

## How sync works

1. The profile and game list are refreshed from Steam (`SteamService`).
2. Games that need syncing go into `IQueueService<UserGameEntity>`, which skips duplicates by user and app.
3. `AchievementsSyncBackgroundService` runs several `AchievementsWorkerService` loops that fetch and save each game's achievements.
4. Status is saved on `UserGameEntity`, and the queue is rebuilt from it after a restart.

The game list comes from the Steam Web API, with community XML as the fallback. Profiles work the other way round. Steam throttles, omits fields and returns empty bodies, so handle missing data as a normal case.

## Data rules

These have caused real bugs:

- **Scope unlocks to the player.** Filter `UserAchievements` by `UserId` before joining. Otherwise one player's unlock hides another player's locked achievement.
- **`Percent == -1` means the global rate is unknown.** It is not 0%. Never rank it as rare or easy.
- **`LastPlayedAt` holds only what Steam returned.** Never fill it with the current time. `PlayDetectedAt` records when SAV noticed play, and the UI must not show it as a play date.
- **Playtime is stored as a string of hours.** Parse it with `PlaytimeHours`.
- **Timestamps are mixed.** `LastPlayedAt` and `PlayDetectedAt` are local time; fields ending in `Utc` are UTC. Check before comparing.

## Database changes

Migrations run automatically at startup against users' existing databases, so they must preserve data. Never edit a migration that has shipped; add a new one:

```powershell
dotnet ef migrations add <Name> --project Sav.Infrastructure --startup-project Sav.Infrastructure
dotnet ef migrations has-pending-model-changes --project Sav.Infrastructure --startup-project Sav.Infrastructure
```

## Conventions

**General**
- Match the surrounding file. Keep changes small and don't reformat unrelated code.

**Comments**
- Default to none. Add one only when a reader would otherwise get the code wrong, such as a Steam quirk or a non-obvious constraint.
- Keep it to one short line. This includes XML docs and JSDoc, which are not required on public members.
- Don't restate names or code, label sections (`// State`, `// Lifecycle hooks`), or explain your change or what the code used to do.
- If a clearer name removes the need for a comment, rename instead.

```csharp
// Bad: Get the achievements that have a known percent
// Good: -1 means Steam published no rate
.Where(a => a.Percent != -1)
```

**Backend**
- Nullable reference types are on. Don't add new nullable warnings; older files already have some.
- Keep controllers thin: queries belong in repositories, Steam logic in services.
- Use `AsNoTracking()` for read-only queries, and page or filter in SQL. Lazy loading is on, so watch for N+1 queries.
- Register shared services in `AddSavCoreServices`, and mode-specific ones in `Startup`.
- AutoMapper configuration is validated at startup, so an unmapped member stops the app.

**Frontend**
- Use `<script setup lang="ts">`, scoped SCSS and the `@/` alias.
- Make all API calls through `src/api/api.ts`, which adds the Steam ID header and reports errors. Pass `silent` when the page shows its own error state.
- When an API response changes, update the matching type in `src/models/API`.
- Ignore responses that arrive after the selected player changes. `PerfectGamesPage.vue` shows the request-token pattern.
- Give lists loading, empty and error states, with a retry.
- Use the `--sav-*` colours from `App.vue`. Layouts must work on phone widths.
- Keep existing URLs working. Page paths are in `helpers/routing.ts`, redirects in `router/legacyRedirects.ts`.
- In the UI, "closest" achievements are called **Most Common** and completed games are called **Perfect**. Code still uses the older names.

## Tests

- Add a regression test for every bug fix. Repository tests use in-memory SQLite; follow `UserEntityRepositoryTests`.
- For queries over player data, test with two players who own the same game.
- Never call the real Steam API or use real settings, keys or databases in tests.

Before finishing, run the checks for what you touched: `dotnet test` for backend changes, `npm test` and `npx vue-tsc --noEmit` for frontend changes. For UI changes, also check the page in a browser. Report anything you couldn't verify.

## Safety

- Never log, return or commit a Steam API key. Mask `key=` in logged URLs, as `SteamApiClientService` does.
- Don't delete or overwrite `sav.db` or the desktop `settings.json`; they hold the developer's real data.
- Files ignored through `.gitignore` or `.git/info/exclude` are private. Don't commit them or refer to them in tracked files.

## Git

- Commit messages are a single subject line in the imperative, with no body: `Hide fully unlocked games from Most Common`.
- Commit or push only when asked. Never rewrite pushed commits without approval.
- Leave uncommitted changes you didn't make alone.
- When changing the version, update both `Directory.Build.props` and `buildVersion` in `Sav.WebApp/electron.manifest.json`.
