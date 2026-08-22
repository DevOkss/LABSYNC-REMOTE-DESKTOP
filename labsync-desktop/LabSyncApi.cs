using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace labsync_desktop
{
    /// <summary>
    /// REST client for the LABSYNC desktop API.
    /// </summary>
    public class LabSyncApi
    {
        private readonly HttpClient _http;
        private string _deviceIdentifier;
        private string _deviceToken;

        public LabSyncApi()
        {
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        public string DeviceIdentifier => _deviceIdentifier;

        public bool IsAuthenticated => !string.IsNullOrEmpty(_deviceToken);

        public void SetCredentials(string deviceIdentifier, string deviceToken)
        {
            _deviceIdentifier = deviceIdentifier;
            _deviceToken = deviceToken;
        }

        /// <summary>
        /// Returns the list of laboratories available for registration.
        /// </summary>
        public async Task<List<Laboratory>> GetLaboratoriesAsync()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, AgentConfig.ServerBaseUrl + "/api/desktop/laboratories");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var response = await _http.SendAsync(request);
            var content = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                throw new LabSyncApiException((int)response.StatusCode, content, "/api/desktop/laboratories");
            }

            var result = new List<Laboratory>();
            var body = JObject.Parse(content);
            var array = body["laboratories"] as JArray;
            if (array == null)
            {
                return result;
            }

            foreach (var item in array)
            {
                result.Add(new Laboratory
                {
                    Id = item["id"]?.ToObject<long?>(),
                    Code = item["code"]?.ToString(),
                    Name = item["name"]?.ToString(),
                });
            }
            return result;
        }

        /// <summary>
        /// Registers the PC with the supplied identifier and returns the newly
        /// issued device token when first registration occurs.
        /// </summary>
        public async Task<RegisterResult> RegisterAsync(string deviceIdentifier, string laboratoryCode, int unitNumber, JObject specs = null)
        {
            var payload = new JObject
            {
                ["device_identifier"] = deviceIdentifier,
                ["hostname"] = Environment.MachineName,
                ["laboratory_code"] = laboratoryCode,
                ["unit_number"] = unitNumber,
                ["agent_version"] = AgentConfig.AgentVersion,
            };
            if (specs != null)
            {
                payload["specs"] = specs;
            }

            var body = await SendAsync(HttpMethod.Post, "/api/desktop/register", payload, authenticated: false);

            var token = body["device_token"]?.ToString();
            return new RegisterResult
            {
                ComputerId = body["device"]?["computer_id"]?.ToObject<int?>(),
                LaboratoryCode = body["device"]?["laboratory"]?["code"]?.ToString(),
                LaboratoryName = body["device"]?["laboratory"]?["name"]?.ToString(),
                UnitNumber = body["device"]?["unit_number"]?.ToObject<int?>(),
                DeviceToken = token,
            };
        }

        /// <summary>
        /// Unregisters this PC from the server. Requires an authenticated device.
        /// </summary>
        public async Task UnregisterAsync()
        {
            await SendAsync(HttpMethod.Post, "/api/desktop/unregister", new JObject(), authenticated: true);
        }

        public async Task<AuthResult> AuthAsync()
        {
            var body = await SendAsync(HttpMethod.Post, "/api/desktop/auth", new JObject(), authenticated: true);
            return new AuthResult
            {
                ComputerId = body["computer"]?["id"]?.ToObject<int?>(),
                Hostname = body["computer"]?["hostname"]?.ToString(),
                UnitNumber = body["computer"]?["unit_number"]?.ToObject<int?>(),
                Status = body["computer"]?["status"]?.ToString(),
                LockState = body["computer"]?["lock_state"]?.ToString(),
                LaboratoryId = body["laboratory"]?["id"]?.ToObject<int?>(),
                LaboratoryCode = body["laboratory"]?["code"]?.ToString(),
                LaboratoryName = body["laboratory"]?["name"]?.ToString(),
            };
        }

        /// <summary>
        /// Sends a heartbeat and returns any pending commands plus the current
        /// admin unlock hash (if the server includes one).
        /// </summary>
        public async Task<HeartbeatResult> HeartbeatAsync(string status, string lockState)
        {
            var payload = new JObject
            {
                ["status"] = status,
                ["lock_state"] = lockState,
                ["agent_version"] = AgentConfig.AgentVersion,
            };

            var body = await SendAsync(HttpMethod.Post, "/api/desktop/heartbeat", payload, authenticated: true);
            return new HeartbeatResult
            {
                Commands = ParseCommands(body["commands"]),
                AdminUnlockHash = body["admin_unlock_hash"]?.ToString(),
            };
        }

        /// <summary>
        /// Pushes the local admin unlock hash to the server so the web side stays
        /// in sync with the password set on this PC.
        /// </summary>
        public async Task SetAdminUnlockHashAsync(string adminUnlockHash)
        {
            var payload = new JObject { ["admin_unlock_hash"] = adminUnlockHash };
            await SendAsync(HttpMethod.Post, "/api/desktop/admin-unlock", payload, authenticated: true);
        }

        public async Task SendStatusAsync(string status, string lockState)
        {
            var payload = new JObject
            {
                ["status"] = status,
                ["lock_state"] = lockState,
                ["agent_version"] = AgentConfig.AgentVersion,
            };

            await SendAsync(HttpMethod.Post, "/api/desktop/status", payload, authenticated: true);
        }

        public async Task ReportCommandResultAsync(long commandId, string status, string result)
        {
            var payload = new JObject
            {
                ["status"] = status,
                ["result"] = result,
            };

            await SendAsync(HttpMethod.Post, $"/api/desktop/commands/{commandId}/result", payload, authenticated: true);
        }

        /// <summary>
        /// Validates a student access code on the server. The code is consumed
        /// server-side and a usage session is started for this PC.
        /// </summary>
        public async Task<AccessCodeResult> ValidateAccessCodeAsync(string code)
        {
            var payload = new JObject { ["code"] = code };
            var body = await SendAsync(HttpMethod.Post, "/api/desktop/access", payload, authenticated: true);
            return new AccessCodeResult
            {
                Code = body["access"]?["code"]?.ToString(),
                StudentFullName = body["access"]?["student"]?["full_name"]?.ToString(),
                StudentNumber = body["access"]?["student"]?["student_number"]?.ToString(),
                SessionId = body["session"]?["id"]?.ToObject<long?>(),
            };
        }

        public async Task StartUsageAsync(UsageStartRequest request)
        {
            var payload = new JObject
            {
                ["action"] = "start",
                ["access_type"] = request.AccessType,
                ["user_id"] = request.UserId,
                ["student_id"] = request.StudentId,
                ["teacher_id"] = request.TeacherId,
                ["class_id"] = request.ClassId,
                ["purpose"] = request.Purpose,
                ["started_at"] = request.StartedAt?.ToString("O"),
            };

            await SendAsync(HttpMethod.Post, "/api/desktop/usage", payload, authenticated: true);
        }

        public async Task EndUsageAsync(DateTime endedAt, int? durationMinutes = null)
        {
            var payload = new JObject
            {
                ["action"] = "end",
                ["ended_at"] = endedAt.ToString("O"),
                ["duration_minutes"] = durationMinutes,
            };

            await SendAsync(HttpMethod.Post, "/api/desktop/usage", payload, authenticated: true);
        }

        private async Task<JObject> SendAsync(HttpMethod method, string path, JObject payload, bool authenticated)
        {
            var request = new HttpRequestMessage(method, AgentConfig.ServerBaseUrl + path);

            if (authenticated)
            {
                if (string.IsNullOrEmpty(_deviceToken))
                {
                    throw new InvalidOperationException("Device token is not set. Register or authenticate first.");
                }

                request.Headers.Add("X-Device-Identifier", _deviceIdentifier);
                request.Headers.Add("X-Device-Token", _deviceToken);
            }

            var json = payload?.ToString(Formatting.None) ?? "{}";
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _http.SendAsync(request);
            var content = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new LabSyncApiException((int)response.StatusCode, content, path);
            }

            return JObject.Parse(content);
        }

        private static List<PcCommand> ParseCommands(JToken commandsToken)
        {
            var result = new List<PcCommand>();
            if (!(commandsToken is JArray array))
            {
                return result;
            }

            foreach (var item in array)
            {
                result.Add(new PcCommand
                {
                    Id = item["id"]?.ToObject<long?>(),
                    Type = item["type"]?.ToString(),
                    Payload = item["payload"]?.ToString(),
                    IssuedAt = item["issued_at"]?.ToString(),
                    Status = item["status"]?.ToString(),
                });
            }

            return result;
        }
    }

    public class Laboratory
    {
        public long? Id { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
    }

    public class RegisterResult
    {
        public long? ComputerId { get; set; }
        public string LaboratoryCode { get; set; }
        public string LaboratoryName { get; set; }
        public int? UnitNumber { get; set; }
        public string DeviceToken { get; set; }
    }

    public class AuthResult
    {
        public long? ComputerId { get; set; }
        public string Hostname { get; set; }
        public int? UnitNumber { get; set; }
        public string Status { get; set; }
        public string LockState { get; set; }
        public long? LaboratoryId { get; set; }
        public string LaboratoryCode { get; set; }
        public string LaboratoryName { get; set; }
    }

    public class HeartbeatResult
    {
        public List<PcCommand> Commands { get; set; }
        public string AdminUnlockHash { get; set; }
    }

    public class PcCommand
    {
        public long? Id { get; set; }
        public string Type { get; set; }
        public string Payload { get; set; }
        public string IssuedAt { get; set; }
        public string Status { get; set; }
    }

    public class UsageStartRequest
    {
        public long? UserId { get; set; }
        public long? StudentId { get; set; }
        public long? TeacherId { get; set; }
        public long? ClassId { get; set; }
        public string AccessType { get; set; }
        public string Purpose { get; set; }
        public DateTime? StartedAt { get; set; }
    }

    public class AccessCodeResult
    {
        public string Code { get; set; }
        public string StudentFullName { get; set; }
        public string StudentNumber { get; set; }
        public long? SessionId { get; set; }
    }

    public class LabSyncApiException : Exception
    {
        public int StatusCode { get; }
        public string ResponseBody { get; }
        public string Path { get; }

        public LabSyncApiException(int statusCode, string responseBody, string path)
            : base($"LABSYNC API {path} returned {statusCode}: {responseBody}")
        {
            StatusCode = statusCode;
            ResponseBody = responseBody;
            Path = path;
        }
    }
}
