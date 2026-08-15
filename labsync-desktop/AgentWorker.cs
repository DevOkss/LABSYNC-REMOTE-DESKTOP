using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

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

        public event Action<string> Log;
        public event Action<string> StateChanged;

        public string Status { get; private set; } = "Stopped";
        public string LockState { get; private set; } = "unknown";
        public string DeviceToken { get; private set; }
        public string LaboratoryCode { get; private set; }
        public int? UnitNumber { get; private set; }

        public AgentWorker()
        {
            _api = new LabSyncApi();
            LockScreen.AccessCodeSubmitted += SubmitAccessCode;
            LockScreen.AdminUnlockRequested += SubmitAdminUnlock;
        }

        private bool SubmitAccessCode(string code)
        {
            try
            {
                var result = _api.ValidateAccessCodeAsync(code).GetAwaiter().GetResult();
                LockScreen.ShowMessage($"Welcome, {result.StudentFullName}! Unlocking...", false);
                LockScreen.CloseOverlay();
                LockState = "unlocked";
                Log?.Invoke($"Access code {code} accepted for {result.StudentFullName}.");

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _api.SendStatusAsync("online", "unlocked");
                    }
                    catch (Exception ex)
                    {
                        Log?.Invoke("Failed to report unlock status: " + ex.Message);
                    }
                });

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
                LockScreen.ShowMessage("Server unreachable. Please contact the laboratory staff.", true);
                Log?.Invoke("Access code validation failed: " + ex.Message);
                return false;
            }
        }

        private bool SubmitAdminUnlock(string ignored)
        {
            // Phase 4: emergency offline admin unlock. The server-side /api/desktop/access
            // endpoint does not accept admin credentials; this is deliberately a local,
            // best-effort fallback that never transmits the administrator's password.
            // See OfflineUnlock for the local-only verification used when the server is down.
            return OfflineUnlock.Attempt();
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
                await RegisterOrAuthenticateAsync();
                await ConnectWebSocketAsync();
                _heartbeatLoop = Task.Run(() => HeartbeatLoopAsync(_cts.Token), CancellationToken.None);
            }
            catch (Exception ex)
            {
                Log?.Invoke("Startup failed: " + ex.Message);
                SetStatus("Error");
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

        private async Task RegisterOrAuthenticateAsync()
        {
            var identifier = AgentConfig.DeviceIdentifier;

            if (!AgentConfig.TryParseIdentity(out var laboratoryCode, out var unitNumber))
            {
                throw new InvalidOperationException(
                    "Hostname does not match the LAB-PC## pattern and no laboratory/unit override is configured.");
            }

            LaboratoryCode = laboratoryCode;
            UnitNumber = unitNumber;
            _api.SetCredentials(identifier, string.Empty);

            // First attempt registration (does not require a token).
            var registered = await _api.RegisterAsync(laboratoryCode, unitNumber);
            _computerId = registered.ComputerId;

            if (!string.IsNullOrEmpty(registered.DeviceToken))
            {
                DeviceToken = registered.DeviceToken;
                _api.SetCredentials(identifier, registered.DeviceToken);
                Log?.Invoke($"Registered as {identifier} ({laboratoryCode} unit {unitNumber}).");
            }
            else
            {
                // Device already registered; authenticate with persisted token.
                DeviceToken = TokenStore.Load();
                if (string.IsNullOrEmpty(DeviceToken))
                {
                    throw new InvalidOperationException(
                        "Device already registered but no device token was found locally. Register on a fresh install or re-link the PC.");
                }
                _api.SetCredentials(identifier, DeviceToken);
                var auth = await _api.AuthAsync();
                _computerId = auth.ComputerId;
                LockState = auth.LockState ?? "unknown";
                Log?.Invoke($"Authenticated as {identifier} ({auth.LaboratoryCode} unit {auth.UnitNumber}).");
            }

            TokenStore.Save(DeviceToken);
            SetStatus("Online");
        }

        private async Task ConnectWebSocketAsync()
        {
            if (_computerId == null)
            {
                return;
            }

            var scheme = AgentConfig.ReverbScheme;
            var url = $"{scheme}://{AgentConfig.ReverbHost}:{AgentConfig.ReverbPort}/app/{AgentConfig.ReverbAppKey}?protocol=7&client=js&version=8.6.0&flash=false";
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

        private async Task HeartbeatLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var commands = await _api.HeartbeatAsync("online", LockState);
                    foreach (var command in commands)
                    {
                        await HandleCommandAsync(command, token);
                    }
                }
                catch (LabSyncApiException ex) when (ex.StatusCode == 401)
                {
                    Log?.Invoke("Device credentials rejected; attempting re-registration.");
                    try
                    {
                        await RegisterOrAuthenticateAsync();
                    }
                    catch (Exception re)
                    {
                        Log?.Invoke("Re-registration failed: " + re.Message);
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

            Log?.Invoke($"Executing command #{command.Id}: {command.Type}");
            SetStatus(Status);

            string result;
            string status;
            try
            {
                result = CommandExecutor.Execute(command.Type, command.Payload);
                status = "completed";

                if (command.Type == "lock")
                {
                    LockState = "locked";
                }
                else if (command.Type == "unlock")
                {
                    LockState = "unlocked";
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

        private void SetStatus(string status)
        {
            Status = status;
            StateChanged?.Invoke(status);
        }

        public void Dispose()
        {
            StopAsync().GetAwaiter().GetResult();
        }
    }
}