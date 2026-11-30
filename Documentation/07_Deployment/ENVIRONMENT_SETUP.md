# ENVIRONMENT_SETUP — Worker Marketplace

Recorded: 2026-11-30 (Windows 11 Pro 10.0.22631). PowerShell is blocked by group policy on this machine;
use Git Bash or the VS Code terminal with bash.

## Installed (verified)
| Tool | Version | Command | Required for |
|---|---|---|---|
| Git | 2.47.0.windows.1 | `git --version` | All |
| Node.js | v24.18.0 | `node -v` | Web/mobile (Phase 5+) |
| npm | 11.16.0 | `npm -v` | Web/mobile |
| .NET SDK | 5.0.408, 6.0.321, 9.0.101 | `dotnet --list-sdks` | Backend — **.NET 10 missing (KI-001)** |
| sqlcmd | ODBC Driver 17 tools | `sqlcmd -?` | DB scripts |
| SQL LocalDB | 13.1 (SQL 2016) — **fails to start (KI-002)** | `sqllocaldb info` | DB |
| VS Code | installed | `code --version` | Editor |

## Required before Phase 2
1. **.NET 10 SDK** (LTS). Verify: `dotnet --list-sdks` shows `10.0.x`.
2. **SQL Server 2022 Developer Edition** (free) + **SSMS**. Verify:
   `sqlcmd -S localhost -E -Q "SELECT @@VERSION"`.
   Development connection string goes in `dotnet user-secrets`, never in `appsettings.json`.
3. EF Core CLI: `dotnet tool install --global dotnet-ef` (version matching EF Core 10).

## Required before Phase 5/7
- Node 24 is fine for Vite. For Expo, check the current Expo SDK's supported Node version at that time.
- Android Studio (emulator) and, for iOS builds, an Apple developer account / EAS Build.

## Secrets policy
- No secrets, connection strings with passwords, API keys, real ID documents or payment credentials in Git.
- Backend: `dotnet user-secrets`; frontend: `.env.local` (git-ignored); CI: GitHub Actions secrets.
