using Newtonsoft.Json.Linq;

namespace labsync_desktop
{
    /// <summary>
    /// Small safe JSON helpers used by the desktop UI to surface server
    /// validation messages without crashing on malformed responses.
    /// </summary>
    internal static class ApiParse
    {
        /// <summary>
        /// Parses a JSON object, returning null for empty/malformed input.
        /// </summary>
        public static JObject SafeParseObject(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                return JObject.Parse(json);
            }
            catch
            {
                return null;
            }
        }
    }
}
