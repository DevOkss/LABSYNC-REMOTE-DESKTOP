# LabSync Desktop — Build & Release Guide

Steps to build the agent and publish a new release. Read this each time you release.

## Quick start (automated)
From the repo root, the script does **everything** below (bump versions → build → installer → zip → notes → commit → tag → push → release), with a confirmation before each git/GitHub step:

```powershell
powershell -ExecutionPolicy Bypass -File build-release.ps1 -Version 1.0.1
```

Add `-DryRun` to build the artifacts and preview the release notes without touching git/GitHub.
The rest of this file documents what the script does, in case you want to do it manually.

## Prerequisites
- Visual Studio 2022 (MSBuild) — or any MSBuild for .NET Framework 4.8.
- Inno Setup 6 (`C:\Program Files (x86)\Inno Setup 6\ISCC.exe`).
- `gh` CLI authenticated against `DevOkss/LABSYNC-AGENT` (public repo, no token expiration; `repo` scope if pushing via PAT).

## 1. Bump the version
- `labsync-desktop\App.config` → `AgentVersion` (e.g. `1.0.1`). The auto-updater compares this against the GitHub release tag, so it **must** be bumped every release.
- `labsync-desktop\Properties\AssemblyInfo.cs` → `AssemblyVersion` / `AssemblyFileVersion`.
- `installer\LabSyncSetup.iss` → `#define AppVersion`.

## 2. Verify the shipped config (before building)
Everything below is baked into the release, and the **auto-updater overwrites each PC's App.config on update**, so `bin\Release\labsync-desktop.exe.config` must be correct for ALL lab PCs:
- `ServerBaseUrl` / `ReverbHost` / `ReverbAppKey` → current server.
- `GitHubToken` → **empty** for public `DevOkss/LABSYNC-AGENT` (no expiration; public releases are readable without auth). Leave empty; do not put a PAT.
- `AgentVersion` matches the tag you will create.

## 3. Build
```powershell
# close any running agent first (it locks the exe)
Get-Process labsync-desktop -ErrorAction SilentlyContinue | Stop-Process -Force

& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" labsync-desktop.sln /t:Build /p:Configuration=Release
```
Output: `labsync-desktop\bin\Release\`.

## 4. Build the installer
```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\LabSyncSetup.iss
```
Output: `installer\Output\LabSyncSetup-<version>.exe` (per-user install, no admin, preserves an existing App.config, creates a Start Menu shortcut, launches the agent).

## 5. Package the auto-update zip
```powershell
Compress-Archive -Path `
  "labsync-desktop\bin\Release\labsync-desktop.exe", `
  "labsync-desktop\bin\Release\Newtonsoft.Json.dll", `
  "labsync-desktop\bin\Release\ReaLTaiizor.dll", `
  "labsync-desktop\bin\Release\labsync-desktop.exe.config" `
  -DestinationPath "labsync-desktop\bin\Release\labsync-desktop-v<version>.zip"
```
Only those 4 files (no `.pdb`/`.xml`). This zip is what deployed agents download and extract.

## 6. Push + create the GitHub release
```powershell
git add -A
git commit -m "Bump to v<version>"
git push

gh release create v<version> `
  "labsync-desktop\bin\Release\labsync-desktop-v<version>.zip" `
  "installer\Output\LabSyncSetup-<version>.exe" `
  --repo DevOkss/LABSYNC-AGENT --title "v<version>" --notes "..."
```
Tag must be `vX.Y.Z` and higher than the current `AgentVersion`. Attach **both** artifacts (zip for auto-update, setup exe for initial install).

## 7. First rollout (only the first time)
Agents already deployed as **1.0.0 have no updater code** — they cannot self-update. For the first release:
1. Run `LabSyncSetup-<version>.exe` on each PC (installs to `%LocalAppData%\Programs\LabSync`).
2. On each PC, **remove the old manual install**: delete the old folder, delete the `LabSync Watchdog` scheduled task, and remove the `HKCU\...\Run\LABSYNC` autostart value — otherwise a stale agent at the old path keeps running.

After that, all future releases (v1.0.2+) apply silently on their own (checked on startup and every 6h, deferred while the PC is locked).