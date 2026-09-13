# LabSync — Agent & Backend Project Summary

> **Purpose of this file:** a complete reference for future AI/development sessions. Read this first before making changes. It documents the desktop agent, the Laravel backend, their contracts, behaviors, build steps, and known gotchas.

---

## 1. Overview

LabSync is a lab-PC management system with two parts:

- **Desktop agent** (`D:\2026 FREELANCE\AVILA\labsync-desktop`) — a Windows Forms app (`.NET Framework 4.8`) that runs in the system tray, registers lab PCs with the server, maintains a heartbeat + realtime connection, and enforces a **full-screen lock overlay** on each PC.
- **Backend** (`D:\2026 FREELANCE\AVILA\labsync`) — a Laravel app providing the REST API + Reverb (WebSocket) realtime layer + web dashboard (Inertia).

**Stack:** C# / WinForms / .NET Framework 4.8 / Newtonsoft.Json / ReaLTaiizor 3.8.2.1 (UI) · PHP 8.2 / Laravel 12 / MySQL / Reverb.

---

## 2. Repositories / folders

```
D:\2026 FREELANCE\AVILA\labsync-desktop\
├── labsync-desktop.sln
├── labsync-desktop\            <- desktop source (all .cs files)
│   ├── bin\Debug\              <- build output
│   ├── Resources\ (bg.png, icon.ico, logo.png)   <- bg=lock bg, icon=form/tray icon, logo=header logo
│   ├── Properties\ (AssemblyInfo, Settings, Resources.resx)
│   └── App.config              <- server/reverb settings (see §6)
└── packages\                   <- Newtonsoft.Json, ReaLTaiizor

D:\2026 FREELANCE\AVILA\labsync\
├── app\
│   ├── Console\Commands\MarkOfflineComputers.php   <- offline detection
│   ├── Events\PcCommandEvent.php                   <- realtime command broadcast
│   ├── Http\Middleware\AuthenticateDevice.php      <- device auth middleware
│   ├── Http\Middleware\EnsureEmailVerified.php     <- student/teacher email gate
│   ├── Http\Controllers\Api\Desktop\DesktopController.php  <- ALL desktop endpoints
│   └── Models\  (Computer, PcDevice, PcCommand, Laboratory, Asset, Otp, AuditLog, ...)
├── database\migrations\
├── routes\api.php  routes\console.php
└── composer.json, .env (REVERB_APP_KEY etc.)
```

**NOTE:** the two folders are separate repos. The desktop repo root is where this file lives.

---

## 3. Desktop agent — file map

| File | Purpose |
|---|---|
| `Program.cs` | Entry point. Branches `--watchdog` / `--watchdog --once` vs normal app. Agent: single-instance Mutex, Task Manager disable, clears stop flag, starts watchdog + scheduled task, installs `LockHandlers`, `--autostart` launches hidden to tray. |
| `Form1.cs` | Main dashboard. Tray icon + menu (Open Dashboard / Lock PC / Exit), status cards (DEVICE, INTERNET, SERVER, LOCK), buttons (Enable Lock, Register/Unregister, Reconnect, Auto-Lock, Change Admin Password, Start-with-Windows), auto-connect, first-run onboarding, password-gated Exit (runs cleanup off the UI thread + logs failures to `error.log`), auto-lock inactivity check, `WndProc` reports offline on `WM_QUERYENDSESSION`. **Friendly 422 handling:** parses `LabSyncApiException.ResponseBody` `errors` to show “Registration blocked: Unit number is already taken…” instead of raw JSON; uses `ApiParse`. |
| `AgentWorker.cs` | Core agent: registration, auth, heartbeat loop, Reverb commands, admin-hash sync. Static `Current`. Public `ValidateAccessCodeAsync`, `NotifyUnlocked`, `ReportOfflineAsync`, `SetAdminPassword`, `SetLockState`. **Deduplicates commands by ID** (Reverb + heartbeat + completion re-broadcast overlap), **auto-reconnects the Reverb socket** on every heartbeat, and **serializes lock-state reports with the heartbeat** (SemaphoreSlim) so a stale heartbeat can't overwrite a fresh lock/unlock. `RegisterAsync` throws if `DeviceToken` is empty (server always issues/rotates token). |
| `LabSyncApi.cs` | REST client. `IsAuthenticated`, `GetLaboratoriesAsync`, `RegisterAsync(identifier,lab,unit,specs)` (always expects `device_token` back), `AuthAsync`, `HeartbeatAsync` (returns `HeartbeatResult` incl. `AdminUnlockHash`), `SendStatusAsync`, `SetAdminUnlockHashAsync`, `UnregisterAsync`, `ValidateAccessCodeAsync`, usage endpoints. Throws `LabSyncApiException(status, body, path)` on non-2xx. |
| `ApiParse.cs` | Safe JSON helper `SafeParseObject(string)` — returns null on empty/malformed, used by `Form1.FriendlyRegisterError` to avoid crashes. |
| `ReverbSocket.cs` | Minimal Pusher-protocol WebSocket client for Laravel Reverb. `GetData()` normalizes `data` (object **or** JSON string) — critical. |
| `CommandExecutor.cs` | `lock` (overlay only, no `LockWorkStation`), `unlock`, `restart`, `shutdown`, `info`. |
| `LockScreen.cs` | Fullscreen topmost overlay + `RoundedPanel`/`ShieldIcon`/`MaroonSkin` helpers. White input pill (plain `TextBox` + GDI+ chevron button), hint placeholder, `ResetState()` on reopen, `ProcessCmdKey` blocks only Tab, `WndProc` blocks `WM_CLOSE`/Alt+F4 but allows `WM_QUERYENDSESSION`, enables `KeyboardGuard` on open. Footer shows a **live internet status** (● Connected / ● Offline, 5s timer) next to the admin sign-in; lock glyph is vertically centered against the "STUDENT ACCESS" header. |
| `OfflineUnlock.cs` | Salted SHA-256 (`salt:hex`) hash + `Verify`/`CreateHash` + `Attempt(Form owner)`. |
| `OfflineUnlockPrompt.cs` | Password prompt dialog (custom text + OK-button label). |
| `AdminPasswordForm.cs` | Set/change admin password; requires current password if one is set. |
| `AutoLock.cs` | Persists the auto-lock idle timeout (`%LocalAppData%\LABSYNC\auto-lock-minutes`, 0 = off) + `IdleSeconds()` via `GetLastInputInfo`. |
| `AutoLockSettingsForm.cs` | Sets the idle timeout; **requires the admin password**. |
| `RegistrationForm.cs` | Manual registration: PC name, lab dropdown (from server), unit number, live specs preview, `LoadingOverlay` while fetching labs. |
| `TokenStore.cs` | Persists device token + device identifier (`%LocalAppData%\LABSYNC\`). |
| `AdminCredentialStore.cs` | Local admin hash + pending-sync flag; fallback to `App.config OfflineAdminHash`. |
| `LockStateStore.cs` | Persists "was locked" flag for re-lock after reboot. |
| `LockHarden.cs` | Task Manager registry toggle (`HKCU\...\Policies\System\DisableTaskMgr`). |
| `KeyboardGuard.cs` | Low-level `WH_KEYBOARD_LL` hook blocking the Windows key + Alt+Tab while locked. |
| `LoadingOverlay.cs` | Translucent full-screen overlay with a centered message (replaces spinners). |
| `Watchdog.cs` | `--watchdog` mode: every 30s restarts a killed agent; stop-flag aware; `EnsureWatchdogRunning`/`StopWatchdog`; process detection via WMI command line. |
| `WatchdogScheduler.cs` | Registers a Task Scheduler task running `--watchdog --once` every 5 min. |
| `LockHandlers.cs` | One-time wiring of lock unlock events (student code + admin unlock), independent of the agent window. |
| `AutoStart.cs` | `HKCU\...\Run\LABSYNC = "<exe>" --autostart`. |
| `SystemInfo.cs` | Specs: OS (registry ProductName+build, Win11 heuristic), CPU (registry), RAM (ComputerInfo), storage (WMI `MSFT_PhysicalDisk`, SSD/HDD), GPU (registry display class). |
| `AgentConfig.cs` | App.config accessors + hostname identity helpers. |

**UI helpers live in `LockScreen.cs`:** `RoundedPanel`, `ShieldIcon` (headers/footer now use the `logo.png` image instead), `MaroonSkin` (shared Material skin).

**Resources:** `icon.ico` = form + tray icon, `logo.png` = dashboard/lock headers, `bg.png` = lock background — all **embedded in `Properties\Resources.resx` as base64** (re-embed after replacing the files on disk).

---

## 4. Desktop behavior (important flows)

### Registration (manual — no auto-register)
1. If not registered, the app prompts to register (manual launch only).
2. `RegistrationForm`: enter PC name/number, **select laboratory** (loaded from `GET /api/desktop/laboratories`), unit number, review specs preview (OS/CPU/RAM/Storage/GPU), click Register.
3. `AgentWorker.RegisterAsync` → `POST /api/desktop/register` → saves token + identifier → auto-connects. **Server validates per-lab uniqueness:** `unit_number` and `hostname` (PC Name free-text) must be unique within the selected laboratory (422 `errors.unit_number` / `errors.hostname`); same values may repeat across labs. **Friendly error** is shown via `Form1.FriendlyRegisterError`.
4. Server **auto-creates the Computer (lab+unit) and an Asset** `System Unit (PC##)` with `location_id = laboratory.id` + assignment/movement history (see §5). `brand_model` is the `System Unit (PC##)` name (zero-padded).
5. `Register PC` button shows when unregistered; `Unregister` shows when registered.

### Connection (auto — no Start button)
- Registered → `EnsureConnectedAsync` auto-connects (auth + Reverb socket + heartbeat).
- Server card states: **Unregistered** (gray) / **Connected** (green, `Status=Online`) / **Error** (red) / Connecting.
- **Reconnect** button when registered.
- Heartbeat every **5s** reports `status=online` → PC shows online on the web. If the Reverb socket drops, it is **re-established on the next heartbeat** so commands keep arriving in realtime (heartbeat polling is the fallback).

### Lock screen
- Opens via: Enable Lock button, server `lock` command, restart re-lock (`LockStateStore.WasLocked()`), or **auto-lock on inactivity**.
- **Auto-lock:** `AutoLock.Minutes` (persisted `%LocalAppData%\LABSYNC\auto-lock-minutes`, 0 = off) — the UI timer checks `GetLastInputInfo` idle time every second and locks when idle ≥ timeout. The timeout is changed via the **Auto-Lock** dashboard button, which **requires the admin password** (`AutoLockSettingsForm`). The LOCK card sub-label shows the current timeout.
- **Overlay only** (does not call `LockWorkStation`).
- Unlock paths:
  - **Student access key** → server `POST /api/desktop/access` (needs agent connected).
  - **Instructor remote** → server `lock`/`unlock` command via heartbeat/realtime.
  - **Admin password** → `OfflineUnlock.Attempt` (local hash) — works offline/unregistered.
- Hardening: Task Manager disabled while agent runs, `KeyboardGuard` blocks Win+Tab/Alt+Tab, Alt+F4 blocked, Tab blocked, window+tray hidden while locked.

### Admin password (offline + online)
- Local copy: `AdminCredentialStore` (`%LocalAppData%\LABSYNC\admin-hash`).
- Online copy: **per-computer override** `computers.admin_unlock_hash`, falling back to the **laboratory default** `laboratories.admin_unlock_hash`. The heartbeat returns the effective hash (override wins), so the desktop stays in sync with whichever source changed.
- Change requires the **current** password (when one is set). New hash pushed to server → stored on this **computer** only (`POST /api/desktop/admin-unlock`); offline changes are flagged **pending** and retried on heartbeat.
- Heartbeat returns `admin_unlock_hash` → desktop applies server changes (unless a local change is pending).
- The web console (`/computers/{lab}` → Admin Password) can also push a new hash lab-wide or per-PC; connected agents update instantly via a `set_admin_unlock` command, offline ones sync on reconnect. Hash format is shared (`salt:hex`, `sha256(salt+password)`) so web-set and local-set passwords interoperate.

### Command handling & status sync
- Commands arrive via **Reverb** (instant) and the **heartbeat poll** (fallback). The same command can be delivered by both plus the (now-removed) completion re-broadcast — `AgentWorker` deduplicates by command ID so it executes **once**.
- After executing `lock`/`unlock` the agent **immediately reports the new lock state** (`POST /api/desktop/status`). This report and the heartbeat send are serialized with a SemaphoreSlim so a heartbeat carrying the pre-command state can't overwrite the fresh state on the server.

### Background / tray / self-healing
- Window X hides to tray; Exit requires the admin password.
- **Watchdog:** agent + `--watchdog` watch each other (restart within ~30s); Task Scheduler `--watchdog --once` every 5 min as a safety net.
- **Graceful exit:** stop flag set → watchdog stops → no restart. Agent reports `offline`. Exit cleanup runs off the UI thread with a timeout (no deadlock) and never crashes; failures log to `%LocalAppData%\LABSYNC\error.log`.
- **Shutdown:** `WM_QUERYENDSESSION` → best-effort offline report → process ends.

### Offline detection
- Agent killed/closed → server's `labsync:mark-offline` (runs every minute, threshold 60s) marks the PC offline.
- Graceful exit and shutdown send `offline` immediately (best effort).

---

## 5. Backend — endpoints & contracts

All under `/api/desktop`. `device.auth` = `X-Device-Identifier` + `X-Device-Token` headers (middleware `AuthenticateDevice`).

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `laboratories` | no | `{ "laboratories": [{id, code, name}] }` (active labs for the picker) |
| POST | `register` | no | Register/link a PC. Body: `device_identifier, hostname, laboratory_code, unit_number, agent_version, specs{os,cpu,memory,storage,gpu,hostname,agent_version}`. **Per-lab uniqueness** enforced for `unit_number`/`hostname` (422 `errors`). Returns `device.computer_id, device.laboratory, unit_number` and `device_token` **always issued/rotated** (fresh install or re-register). Auto-creates Computer + Asset `System Unit (PC##)` with `location_id = lab` + assignment/movement. |
| POST | `auth` | yes | `{computer:{id,hostname,unit_number,status,lock_state}, laboratory:{...}}` |
| POST | `heartbeat` | yes | `{status, lock_state, agent_version}` → `{server_time, admin_unlock_hash, commands[]}` (`admin_unlock_hash` = per-computer override **or** lab default) |
| POST | `status` | yes | explicit status update |
| GET | `commands` | yes | pending commands |
| POST | `commands/{id}/result` | yes | report completed/failed. **No re-broadcast** (removed — the completion echo caused command re-delivery loops); a completed `lock`/`unlock` **authoritatively sets `computers.lock_state`** server-side |
| POST | `access` | yes | validate + consume student access code, start usage session |
| POST | `usage` | yes | usage session start/end (`action=start\|end`); end also closes the matching `PcAccessSession` and computes `duration_minutes` |
| POST | `admin-unlock` | yes | `{admin_unlock_hash}` → stored on the **computer** (was: laboratory) so one locker's change doesn't apply lab-wide |
| POST | `unregister` | yes | **Always fully removes** the workstation: deletes `PcDevice` + `Computer` + its System Unit `Asset` (peripherals detached → Storage `Available`), session history preserved via `nullOnDelete` |

**Commands** (type): `lock`, `unlock`, `restart`, `shutdown`, `info`, `set_admin_unlock` (payload = hash). Broadcast as `pc.command` on channel `computer.{computerId}` (`PcCommandEvent`, public channel). `PcCommandEvent` and `PcStatusUpdated` implement **`ShouldBroadcastNow`** — they broadcast synchronously and do **not** require the queue worker.

**Stale command expiry:** when a new command is issued for a PC (`ComputerController`, `TeacherMonitorController`), any still-`pending`/`sent` commands for that computer are marked `failed` ("Superseded by a newer command") so an old lock/unlock can't fire out of order after a fresh one.

**Auto-end of usage sessions** (`UsageSession::endActiveForComputer`): an active usage session for a PC is ended automatically (duration computed from `started_at` → `ended_at`, whole minutes ceil) when the PC is **locked** (`lock_state=locked` reported via heartbeat/status → `recordStatus`) or **offline** (`status=offline` in `recordStatus`, or `labsync:mark-offline` marking a stale PC). Idempotent — no-op when no session is active. Applies to any active session type (student_code / teacher_scheduled / admin).

**Registration auto-creates:**
- `Computer(laboratory_id, unit_number, hostname, status=unknown, lock_state=unknown)` if missing.
- `Asset`: category `System Unit`, name = `System Unit (PC##)` (zero-padded unit), `brand_model` same, `location_id = lab`, `asset_tag = "AST-"+6 random chars`, `condition Good`, `status Available` on storage else `In Use`, linked via `computer.asset_id` + `AssetAssignment` + `AssetMovement(TYPE_ASSIGNMENT)`.
- Maps `specs` → `computer.processor/ram/operating_system/storage_summary/gpu`.

**Unregister:** always deletes `Computer` + its System Unit `Asset`; peripherals (`asset_components` where `asset_id = systemUnit`) are detached and returned to Storage (`Available`) via `AssetLocationService` or direct update; `PcDevice` deleted; `pc_access_sessions`/`usage_sessions` null their `computer_id` (history preserved).

---

## 6. App.config (desktop settings)

```xml
<!-- PROD (active for releases): -->
<add key="ServerBaseUrl" value="https://labsync.devokss.online" />
<add key="ReverbHost" value="labsync.devokss.online" />
<add key="ReverbPort" value="443" />
<add key="ReverbScheme" value="wss" />
<add key="ReverbAppKey" value="a7f3c9e21b8d4605f3a2" />
<!-- LOCAL for dev (uncomment to test locally, comment PROD above): -->
<!-- <add key="ServerBaseUrl" value="http://192.168.254.110:8000" /> -->
<!-- <add key="ReverbHost" value="192.168.254.110" /> -->
<!-- <add key="ReverbPort" value="8080" /> -->
<!-- <add key="ReverbScheme" value="ws" /> -->
<!-- <add key="ReverbAppKey" value="16ac9bd3470f825e" /> -->
<add key="HeartbeatIntervalSeconds" value="5" />
<add key="LaboratoryCodeOverride" value="" />
<add key="UnitNumberOverride" value="" />
<add key="OfflineAdminHash" value="salt:hex" />   <!-- fallback only -->
<add key="AgentVersion" value="1.1.3" />
```

**When the server IP changes**, update: `App.config` `ServerBaseUrl` + `ReverbHost` (every deployed agent, then restart the agent — config is read at startup), backend `.env` `APP_URL` + `REVERB_HOST` (and `REVERB_APP_KEY` must match `ReverbAppKey`), and `vite.config.ts` `server.hmr.host`, then rebuild the frontend (`npm run build`) and re-run `php artisan config:clear`. Production values use `https://labsync.devokss.online:443/wss` with `a7f3c9e21b8d...`; local dev uses `http://192.168.254.110:8000:8080/ws` with `16ac9bd3...`.

---

## 7. Build & run

### Desktop
```
& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" labsync-desktop.sln /t:Build /p:Configuration=Debug
```
- `labsync-desktop.exe --autostart` → runs hidden in the tray (creates watchdog + scheduled task).
- `labsync-desktop.exe --watchdog` / `--watchdog --once` → watchdog modes.
- **The csproj is old-style: every new `.cs` file must be added to `<Compile Include=...>` manually.** (`ApiParse.cs` added for friendly errors.)

### Installer + auto-updater
- `installer\LabSyncSetup.iss` → per-user installer (`%LocalAppData%\Programs\LabSync`, no admin). Build:
  ```
  & "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\LabSyncSetup.iss
  ```
- **Self-update:** on startup and every 6h the agent checks the GitHub latest release (`GitHubOwner`/`GitHubRepo` in `App.config`, public `DevOkss/LABSYNC-AGENT`, no token) against `AgentConfig.AgentVersion`. If newer and the PC is unlocked, it downloads the release zip to `%LocalAppData%\LABSYNC\update\`, spawns the new exe with `--selfupdate <staging> <install>`, which stops watchdog + agent, replaces the installed files, and relaunches. *Previous private repo `LABSYNC-REMOTE-DESKTOP` was retired due to PAT expiration; public repo requires no `GitHubToken`.*
- Release workflow (version bump, Release build, ISCC, zip, `gh release create`): see **`RELEASE.md`**. Each release uploads **both** the update zip and the setup exe to `DevOkss/LABSYNC-AGENT`. Fully automated via **`build-release.ps1 -Version X.Y.Z`** (add `-DryRun` to build without pushing).

### Backend (dev)
- API: `php artisan serve --host=192.168.254.110 --port=8000` (must match `ServerBaseUrl`; reachable on the LAN).
- Realtime: `php artisan reverb:start` (port 8080, binds `0.0.0.0`).
- `pc.command` / `pc.status.updated` broadcasts are **synchronous** (`ShouldBroadcastNow`) → the queue worker is **not** required for lock/unlock/status flow. Run `php artisan queue:work` anyway for the remaining queued broadcasts.
- Offline detection → needs: `php artisan schedule:work` (or cron `* * * * * php artisan schedule:run`).
- Migrations: `php artisan migrate`. Lookup seed: `php artisan db:seed --class=LookupDataSeeder` (creates System Unit category, Good condition, Assigned status, labs).
- **Brevo OTP:** `MAIL_MAILER=smtp`, `MAIL_HOST=smtp-relay.brevo.com:587`, `MAIL_SCHEME=` (empty, STARTTLS auto), `MAIL_USERNAME=912666002@smtp-brevo.com`, `MAIL_PASSWORD=xsmtpsib-...`, `MAIL_FROM_ADDRESS=christopher.casipong16@gmail.com`. `OtpService` 3-min expiry, 60s throttle, 5 attempts; `phpunit.xml` uses `MAIL_MAILER=array`.

---

## 8. Known gotchas (learned the hard way)

1. **ReaLTaiizor `MaterialButton` text color** is skin-driven; `ForeColor` is ignored. White text on maroon requires `MaterialColorScheme(..., MaterialTextShade.WHITE)` + `UseAccentColor`. The input field uses a **plain `TextBox`** (MaterialTextBoxEdit is obsolete/gray).
2. **`ProcessCmdKey => true` blocks all typing** — only block `Tab` (lock screen).
3. **Single-line `TextBox` height is font-locked** — center it manually in a taller pill.
4. **`DrawToBitmap` misses overlays / shows DPI/title-bar artifacts** — verify UI with a real screen capture (`CopyFromScreen`), not DrawToBitmap.
5. **Win+Tab / Alt+Tab** can't be blocked by normal key handling — a low-level `WH_KEYBOARD_LL` hook is required (already in `KeyboardGuard`).
6. **The running app locks `bin\Debug\labsync-desktop.exe`** — close it (and its watchdog) before rebuilding; also delete the `LabSync Watchdog` scheduled task and restore the `DisableTaskMgr` registry value after manual tests.
7. **Watchdog + scheduled task** point at the **current exe path** (bin\Debug during dev). In production the exe must be installed to a stable path.
8. **`App.config`** contains prod `ReverbAppKey` (`a7f3c9e21b8d...`); local uses `16ac9bd...` (must match backend `.env` `REVERB_APP_KEY`).
9. **DPI**: the app is DPI-unaware; Windows stretches it on scaled displays (screen coordinates = logical × scale).
10. **Backend realtime** for `pc.command` / `pc.status.updated` is now **synchronous** (`ShouldBroadcastNow`) — no `queue:work` needed for the lock/unlock flow. Heartbeat polls commands every **5s** regardless, and the agent **auto-reconnects the Reverb socket** on each heartbeat if it drops.
11. **Images are embedded in the resx as base64** — replacing `Resources\icon.ico` / `logo.png` / `bg.png` on disk does **not** update the app until the resx `<data>` values are re-encoded (update `Resources.resx` + rebuild).
12. **Graceful exit** must never block/crash: the offline report + worker stop run on a background thread with a timeout; failures are logged to `%LocalAppData%\LABSYNC\error.log`.
13. **Commands can be delivered twice** (Reverb + heartbeat poll) — `AgentWorker` deduplicates by command ID. The old `commands/{id}/result` re-broadcast (which echoed the command back to the agent) was **removed** server-side; it caused lock/unlock oscillation.
14. **Stale heartbeat vs fresh lock state** — a heartbeat request built before a lock/unlock could overwrite the new state if it arrived after the status report. The agent serializes the heartbeat send and lock-state reports with a SemaphoreSlim, and `commands/{id}/result` authoritatively sets `computers.lock_state` on completion. Don't "optimize" this away.
15. **Stale pending commands** — old `pending` commands are marked `failed` ("Superseded") server-side whenever a new command is issued for a PC, so an old lock/unlock can't fire after a fresh one. Don't remove that expiry.
16. **`App.config` is read at startup** — after changing `ServerBaseUrl`/`ReverbHost` (IP change), every agent must be **restarted** to pick up the new values; a running agent keeps using the old IP.
17. **Admin unlock hash is now per-computer** — `computers.admin_unlock_hash` overrides the `laboratories.admin_unlock_hash` default. The desktop's own password push stores on its computer only; the web can push lab-wide (clears overrides) or per-PC.
18. **`LabSyncApiException.ResponseBody` is the raw JSON 422 body** — `Form1.FriendlyRegisterError` parses `errors` (`errors.unit_number[0]`, `errors.hostname[0]`) for a friendly “Registration blocked” message; don't show the raw exception (it leaks JSON). `ApiParse.SafeParseObject` prevents crashes on malformed bodies.
19. **`REVERB_APP_KEY` must match `ReverbAppKey`** — desktop `App.config` `ReverbAppKey` and backend `.env` `REVERB_APP_KEY` must be identical (`16ac...` local, `a7f3c9e...` prod) or Reverb auth fails with 403.
20. **PC Name (hostname) is free-text per-lab** — validated as unique within the laboratory only; same name may repeat across labs.

---

## 9. Verification approach (how we test)

- Temporary C# probes (compiled with the .NET Framework `csc`) reference `labsync-desktop.exe` and drive the real forms/APIs, printing status + saving screenshots. They run from a temp dir to avoid stale-assembly issues.
- Backend: direct HTTP calls (Invoke-RestMethod) + `php artisan tinker` to inspect DB state; register → heartbeat → admin-unlock → unregister round-trips verified live. **422 `errors` JSON for duplicate unit/hostname per lab** verified via `Invoke-RestMethod` against `POST /api/desktop/register`.
- UI colors/geometry are validated by **pixel-sampling real screen captures**.

---

## 10. Notes for the next update

- Adding a desktop feature → new `.cs` + csproj entry; keep `LockHandlers`/`AgentWorker.Current` decoupling; respect the tray/background model; keep lock hardening (KeyboardGuard, Tab-block, Alt+F4 block, overlay-only lock); keep exit cleanup non-blocking + logged.
- Changing a UI image → re-embed the new bytes into `Resources.resx` and rebuild.
- Adding a backend endpoint → `routes/api.php` + `DesktopController` method; keep the device-auth header contract; update this file.
- If the backend sends new fields, keep heartbeat responses additive (`admin_unlock_hash` pattern).
- **Server IP changed?** Update `App.config` (`ServerBaseUrl`, `ReverbHost`) on every agent + restart; `.env` (`APP_URL`, `REVERB_HOST`); `vite.config.ts` (`server.hmr.host`); rebuild the frontend; `php artisan config:clear`. See §6. Production uses `192.168.254.110:8000:8080/ws` local, `https://labsync.devokss.online:443/wss` prod.
- **Admin unlock hash** is resolved as `computers.admin_unlock_hash ?? laboratories.admin_unlock_hash` (`DesktopController::adminUnlockHashFor`) — keep that precedence when changing auth flows.
- **Keep command flow rules intact:** no re-broadcast on `commands/{id}/result`; expire stale pending commands on new issuance; desktop must dedupe by command ID and serialize lock-state reports with the heartbeat.
- **Keep registration rules:** per-lab `unit_number`/`hostname` uniqueness; `System Unit (PC##)` naming; `location_id = lab` with assignment/movement; `device_token` always issued/rotated (never null).

