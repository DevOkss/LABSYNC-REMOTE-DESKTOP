using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using labsync_lan;

namespace labsync_desktop
{
    /// <summary>
    /// Coordinates registration, authentication, heartbeats, the Reverb
    /// WebSocket connection and command execution for a lab PC.
    /// </summary>
    public class AgentWorker : IDisposable
    {
        private readonly LabSyncApi _api;
        private ReverbSocket _socket;
        private CancellationTokenSource _cts;
        private Task _heartbeatLoop;
        private long? _computerId;
        private readonly ConcurrentDictionary<long, byte> _processedCommands = new ConcurrentDictionary<long, byte>();
        private readonly SemaphoreSlim _statusGate = new SemaphoreSlim(1, 1);

        public event Action<string> Log;
        public event Action<string> StateChanged;

        public string Status { get; private set; } = "Stopped";
        public string LockState { get; private set; } = "unknown";
        public string DeviceToken { get; private set; }
        public string LaboratoryCode { get; private set; }
        public int? UnitNumber { get; private set; }
        public bool IsRunning => _cts != null;

        /// <summary>The most recently created worker, reachable from the lock overlay.</summary>
        public static AgentWorker Current { get; private set; }

        public AgentWorker()
        {
            _api = new LabSyncApi();
            Current = this;
        }

        /// <summary>
        /// Validates a student access code against the server. On success the code is
        /// consumed, the overlay closes and the unlock is reported to the server.
        /// </summary>
        public async Task<bool> ValidateAccessCodeAsync(string code)
        {
            try
            {
                var result = await _api.ValidateAccessCodeAsync(code);
                LockScreen.ShowMessage($"Welcome, {result.StudentFullName}! Unlocking...", false);
                LockScreen.CloseOverlay();
                Log?.Invoke($"Access code {code} accepted for {result.StudentFullName}.");

                _ = SendLockStateAsync("unlocked");

                return true;
            }
            catch (LabSyncApiException ex)
            {
                var message = ex.StatusCode == 422 ? "Invalid or expired access code." : "Server error. Try again.";
                LockScreen.ShowMessage(message, true);
                return false;
            }
            catch (Exception ex)
            {
                LockScreen.ShowMessage(
                    _api.IsAuthenticated ? "Server unreachable. Please contact the laboratory staff." : "Agent is not connected. Ask a lab administrator to unlock this PC.",
                    true);
                Log?.Invoke("Access code validation failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Marks the PC unlocked (e.g. after a local admin unlock) and reports the
        /// new state to the server when the agent is connected.
        /// </summary>
        public void NotifyUnlocked()
        {
            _ = SendLockStateAsync("unlocked");
        }

        public async Task StartAsync()
        {
            if (_cts != null)
            {
                return;
            }

            _cts = new CancellationTokenSource();

            Log?.Invoke("Starting agent...");
            SetStatus("Starting");

            try
            {
                await AuthenticateAsync();
                await ConnectWebSocketAsync();
                _heartbeatLoop = Task.Run(() => HeartbeatLoopAsync(_cts.Token), CancellationToken.None);
            }
            catch (Exception ex)
            {
                Log?.Invoke("Startup failed: " + ex.Message);
                SetStatus("Error");
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
                throw;
            }
        }

        public async Task StopAsync()
        {
            if (_cts == null)
            {
                return;
            }

            _cts.Cancel();
            if (_socket != null)
            {
                await _socket.DisconnectAsync();
            }
            _cts = null;
            SetStatus("Stopped");
        }

        /// <summary>
        /// Manually registers this PC with the server using the user-provided
        /// identifier, laboratory and unit. Persists the token and identifier.
        /// </summary>
        public async Task RegisterAsync(string identifier, string laboratoryCode, int unitNumber, Newtonsoft.Json.Linq.JObject specs = null)
        {
            _api.SetCredentials(identifier, string.Empty);
            var registered = await _api.RegisterAsync(identifier, laboratoryCode, unitNumber, specs);
            _computerId = registered.ComputerId;

            if (string.IsNullOrEmpty(registered.DeviceToken))
            {
                throw new InvalidOperationException("The server did not issue a device token for this PC.");
            }

            DeviceToken = registered.DeviceToken;
            _api.SetCredentials(identifier, DeviceToken);
            LaboratoryCode = registered.LaboratoryCode ?? laboratoryCode;
            UnitNumber = registered.UnitNumber ?? unitNumber;
            TokenStore.Save(DeviceToken);
            TokenStore.SaveIdentifier(identifier);
            LockState = "unknown";
            Log?.Invoke($"Registered {identifier} as {LaboratoryCode} unit {UnitNumber}.");
            SetStatus("Registered");
        }

        /// <summary>
        /// Unregisters the PC from the server. Requires the local admin password.
        /// The device is only removed when the server confirms.
        /// </summary>
        public async Task UnregisterAsync(string adminPassword)
        {
            var hash = AdminCredentialStore.LoadHash();
            if (string.IsNullOrWhiteSpace(hash) || !OfflineUnlock.Verify(adminPassword, hash))
            {
                throw new InvalidOperationException("Invalid admin password. Unregistration cancelled.");
            }

            if (string.IsNullOrEmpty(DeviceToken))
            {
                DeviceToken = TokenStore.Load();
                var identifier = TokenStore.LoadIdentifier();
                if (!string.IsNullOrEmpty(identifier))
                {
                    _api.SetCredentials(identifier, DeviceToken ?? string.Empty);
                }
            }

            if (string.IsNullOrEmpty(DeviceToken))
            {
                throw new InvalidOperationException("This PC is not registered.");
            }

            await _api.UnregisterAsync();

            DeviceToken = null;
            _computerId = null;
            LaboratoryCode = null;
            UnitNumber = null;
            LockState = "unknown";
            TokenStore.Clear();
            Log?.Invoke("Device unregistered.");
            SetStatus("Stopped");
        }

        private async Task AuthenticateAsync()
        {
            var identifier = TokenStore.LoadIdentifier() ?? AgentConfig.DeviceIdentifier;
            DeviceToken = TokenStore.Load();
            if (string.IsNullOrEmpty(DeviceToken))
            {
                throw new InvalidOperationException(
                    "This PC is not registered yet. Register it from the dashboard first.");
            }

            _api.SetCredentials(identifier, DeviceToken);
            var auth = await _api.AuthAsync();
            _computerId = auth.ComputerId;
            LockState = auth.LockState ?? "unknown";
            LaboratoryCode = auth.LaboratoryCode;
            UnitNumber = auth.UnitNumber;
            SetStatus("Online");
            Log?.Invoke($"Authenticated as {identifier} ({auth.LaboratoryCode} unit {auth.UnitNumber}).");
        }

        private async Task ConnectWebSocketAsync()
        {
            if (_computerId == null)
            {
                return;
            }

            var scheme = AgentConfig.ReverbScheme;
            var url = $"{scheme}://{AgentConfig.ReverbHost}:{AgentConfig.ReverbPort}/app/{AgentConfig.ReverbAppKey}?protocol=7&client=js&version=8.6.0&flash=false";

            if (_socket != null)
            {
                try
                {
                    await _socket.DisconnectAsync();
                }
                catch
                {
                    // Best effort; the new socket replaces it anyway.
                }
            }

            _socket = new ReverbSocket(url);
            _socket.On("pc.command", data =>
            {
                var command = new PcCommand
                {
                    Id = data["command"]?["id"]?.ToObject<long?>(),
                    Type = data["command"]?["type"]?.ToString(),
                    Payload = data["command"]?["payload"]?.ToString(),
                    Status = data["command"]?["status"]?.ToString(),
                };
                _ = HandleCommandAsync(command, _cts?.Token ?? CancellationToken.None);
            });
            _socket.Connected += () => Log?.Invoke("Realtime connection established.");
            _socket.Disconnected += () => Log?.Invoke("Realtime connection lost.");
            _socket.Error += ex => Log?.Invoke("Realtime error: " + ex);

            try
            {
                await _socket.ConnectAsync($"computer.{_computerId}", _cts.Token);
            }
            catch
            {
                Log?.Invoke("Realtime connection failed; REST heartbeat remains active.");
            }
        }

        /// <summary>
        /// Re-establishes the Reverb socket if it is not connected so commands
        /// are delivered in realtime instead of only on the heartbeat poll.
        /// </summary>
        private async Task EnsureSocketConnectedAsync(CancellationToken token)
        {
            try
            {
                if (_computerId != null && (_socket == null || !_socket.IsConnected))
                {
                    Log?.Invoke("Realtime socket is down; reconnecting...");
                    await ConnectWebSocketAsync();
                }
            }
            catch (Exception ex)
            {
                Log?.Invoke("Realtime reconnect failed: " + ex.Message);
            }
        }

        private async Task HeartbeatLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    HeartbeatResult result;
                    await _statusGate.WaitAsync();
                    try
                    {
                        result = await _api.HeartbeatAsync("online", LockState);
                    }
                    finally
                    {
                        _statusGate.Release();
                    }

                    SyncAdminUnlock(result.AdminUnlockHash);
                    foreach (var command in result.Commands)
                    {
                        await HandleCommandAsync(command, token);
                    }
                    if (Status != "Online")
                    {
                        SetStatus("Online");
                    }

                    await EnsureSocketConnectedAsync(token);
                }
                catch (LabSyncApiException ex) when (ex.StatusCode == 401)
                {
                    Log?.Invoke("Device credentials rejected.");
                    try
                    {
                        await AuthenticateAsync();
                        Log?.Invoke("Re-authenticated successfully.");
                    }
                    catch (LabSyncApiException re) when (re.StatusCode == 401)
                    {
                        Log?.Invoke("Stored device registration is invalid; re-register from the dashboard.");
                        TokenStore.Clear();
                        _cts?.Cancel();
                    }
                    catch (Exception re)
                    {
                        Log?.Invoke("Re-authentication failed: " + re.Message);
                    }
                }
                catch (Exception ex)
                {
                    Log?.Invoke("Heartbeat failed: " + ex.Message);
                    SetStatus("Offline");
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(AgentConfig.HeartbeatIntervalSeconds), token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        private async Task HandleCommandAsync(PcCommand command, CancellationToken token)
        {
            if (command.Id == null)
            {
                return;
            }

            // The same command can be delivered via Reverb, the heartbeat poll and a
            // completion re-broadcast; execute it only once.
            if (!_processedCommands.TryAdd(command.Id.Value, 0))
            {
                return;
            }

            Log?.Invoke($"Executing command #{command.Id}: {command.Type}");
            SetStatus(Status);

            string result;
            string status;
            try
            {
                if (IsAdminCredentialCommand(command.Type))
                {
                    var hash = command.Payload?.Trim();
                    if (!string.IsNullOrEmpty(hash))
                    {
                        AdminCredentialStore.SaveHash(hash, false);
                        Log?.Invoke("Admin unlock credential updated from server command.");
                    }
                    result = "Admin credential updated.";
                    status = "completed";
                }
                else if (IsWebControlledLockCommand(command.Type))
                {
                    result = "Lock and unlock are only available locally or from the Mother PC.";
                    status = "failed";
                }
                else
                {
                    result = CommandExecutor.Execute(command.Type, command.Payload);
                    status = "completed";
                }
            }
            catch (Exception ex)
            {
                result = ex.Message;
                status = "failed";
            }

            try
            {
                await _api.ReportCommandResultAsync(command.Id.Value, status, result);
                Log?.Invoke($"Command #{command.Id} {status}: {result}");
            }
            catch (Exception ex)
            {
                Log?.Invoke("Failed to report command result: " + ex.Message);
            }
        }

        private static bool IsAdminCredentialCommand(string type)
        {
            return string.Equals(type, "set_admin_unlock", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "set_admin_password", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsWebControlledLockCommand(string type)
        {
            return string.Equals(type, "lock", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "unlock", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Sets the local lock state and immediately reports it to the server so
        /// the web console updates right away. Serialized with the heartbeat so a
        /// stale heartbeat cannot overwrite a fresh lock/unlock state on the server.
        /// </summary>
        private async Task SendLockStateAsync(string lockState)
        {
            // Coalesce: don't send duplicate if already in desired state
            if (LockState == lockState)
            {
                return;
            }
            await _statusGate.WaitAsync();
            try
            {
                // Re-check after acquiring gate
                if (LockState == lockState)
                {
                    return;
                }
                LockState = lockState;
                if (_api.IsAuthenticated)
                {
                    await _api.SendStatusAsync("online", lockState);
                }
            }
            catch (Exception ex)
            {
                Log?.Invoke("Failed to report lock state: " + ex.Message);
            }
            finally
            {
                _statusGate.Release();
            }
        }

        /// <summary>
        /// Keeps the local admin unlock hash in sync with the server: retries any
        /// pending local change, then applies a server-side change (lab personnel
        /// updated the password on the web) unless a local change is still pending.
        /// </summary>
        private void SyncAdminUnlock(string serverHash)
        {
            try
            {
                var localHash = AdminCredentialStore.LoadHash();

                if (AdminCredentialStore.IsPending() && !string.IsNullOrEmpty(localHash))
                {
                    _ = PushAdminUnlockAsync(localHash);
                    return;
                }

                if (!string.IsNullOrEmpty(serverHash) && serverHash != localHash)
                {
                    AdminCredentialStore.SaveHash(serverHash, false);
                    Log?.Invoke("Admin unlock credential updated from server.");
                }
            }
            catch (Exception ex)
            {
                Log?.Invoke("Admin credential sync failed: " + ex.Message);
            }
        }

        private async Task PushAdminUnlockAsync(string hash)
        {
            try
            {
                await _api.SetAdminUnlockHashAsync(hash);
                AdminCredentialStore.SaveHash(hash, false);
                Log?.Invoke("Admin unlock credential synced to server.");
            }
            catch (Exception ex)
            {
                Log?.Invoke("Admin unlock credential sync deferred (offline): " + ex.Message);
            }
        }

        /// <summary>
        /// Sets the admin unlock hash from the dashboard and pushes it to the
        /// server when the agent is connected (otherwise it syncs on the next
        /// heartbeat via the pending flag).
        /// </summary>
        public void SetAdminPassword(string hash)
        {
            if (string.IsNullOrEmpty(hash))
            {
                return;
            }

            AdminCredentialStore.SaveHash(hash, true);
            Log?.Invoke("Admin password set locally; syncing to server...");
            _ = PushAdminUnlockAsync(hash);
        }

        public async Task<LanCommandResult> ExecuteLanCommandAsync(string type, string payload)
        {
            var commandType = (type ?? string.Empty).Trim().ToLowerInvariant();
            if (!IsLanCommandTypeAllowed(commandType))
            {
                return LanCommandResult.Failed(commandType, "Unsupported LAN command.");
            }

            Log?.Invoke("Executing LAN command: " + commandType);

            try
            {
                if (IsAdminCredentialCommand(commandType))
                {
                    var hash = (payload ?? string.Empty).Trim();
                    if (!LooksLikeAdminHash(hash))
                    {
                        return LanCommandResult.Failed(commandType, "Invalid admin credential payload.");
                    }

                    SetAdminPassword(hash);
                    return LanCommandResult.Completed(commandType, "Admin credential updated locally.");
                }

                var result = CommandExecutor.Execute(commandType, payload);
                if (commandType == "lock" || commandType == "unlock")
                {
                    await SendLockStateAsync(commandType == "lock" ? "locked" : "unlocked");
                }
                return LanCommandResult.Completed(commandType, result);
            }
            catch (Exception ex)
            {
                Log?.Invoke("LAN command failed: " + ex.Message);
                return LanCommandResult.Failed(commandType, ex.Message);
            }
        }

        private static bool IsLanCommandTypeAllowed(string type)
        {
            return LanCommands.IsAllowed(type);
        }

        private static bool LooksLikeAdminHash(string hash)
        {
            return !string.IsNullOrWhiteSpace(hash)
                && hash.Length >= 16
                && hash.IndexOf(':') > 0;
        }

        /// <summary>
        /// Best-effort report that the agent is going offline (graceful exit). The
        /// server also marks stale devices offline via its scheduler if this fails.
        /// </summary>
        public async Task ReportOfflineAsync()
        {
            try
            {
                if (_api.IsAuthenticated)
                {
                    await _api.SendStatusAsync("offline", LockState);
                }
            }
            catch
            {
                // Best effort; the server's scheduler catches stale devices.
            }
        }

        public void SetLockState(string lockState)
        {
            LockState = lockState;
        }

        private void SetStatus(string status)
        {
            Status = status;
            StateChanged?.Invoke(status);
        }

        public void Dispose()
        {
            if (Current == this)
            {
                Current = null;
            }
            StopAsync().GetAwaiter().GetResult();
            _statusGate?.Dispose();
        }
    }
}