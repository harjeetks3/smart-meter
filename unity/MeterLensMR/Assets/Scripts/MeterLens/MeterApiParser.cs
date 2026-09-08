using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MeterLens
{
    /// <summary>Explicit token reads preserve nullability and avoid reflection-only DTOs on IL2CPP.</summary>
    public static class MeterApiParser
    {
        public const int MaximumResponseCharacters = 262144;

        private static JObject Root(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > MaximumResponseCharacters)
                throw new FormatException("Empty or oversized response");
            using (var reader = new JsonTextReader(new StringReader(json)))
            {
                reader.DateParseHandling = DateParseHandling.None;
                reader.MaxDepth = 16;
                var root = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read()) throw new FormatException("Trailing JSON content");
                if (root["schemaVersion"]?.Type != JTokenType.Integer || root.Value<int>("schemaVersion") != 1)
                    throw new FormatException("Unsupported schema version");
                return root;
            }
        }

        private static string Text(JToken token, string fallback = null)
        {
            return token?.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string)token)
                ? (string)token : fallback;
        }

        private static double? Number(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return null;
            if (token.Type != JTokenType.Integer && token.Type != JTokenType.Float)
                throw new FormatException("Measurement is not numeric");
            double value = token.Value<double>();
            if (double.IsNaN(value) || double.IsInfinity(value)) throw new FormatException("Non-finite measurement");
            return value;
        }

        private static DateTimeOffset? Instant(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return null;
            string text = Text(token);
            if (text == null || !Regex.IsMatch(text, @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|[+-]\d{2}:\d{2})$")
                || !DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
                throw new FormatException("Invalid timestamp");
            return value.ToUniversalTime();
        }

        public static bool TryReading(string json, out MeterReading reading, out string error)
        {
            reading = null;
            error = "Invalid meter response";
            try
            {
                var root = Root(json);
                var quality = root["quality"] as JObject;
                var freshness = root["freshness"] as JObject;
                string meter = Text(root["meterId"]);
                string status = Text(quality?["status"]);
                string fresh = Text(freshness?["state"]);
                var timestamp = Instant(root["timestamp"]);
                if (meter == null || timestamp == null || quality == null || freshness == null
                    || (status != "ok" && status != "partial") || (fresh != "fresh" && fresh != "stale"))
                    return false;
                double? power = Number(root["powerW"]);
                double? imported = Number(root["energyImportTotalKwh"]);
                double? exported = Number(root["energyExportTotalKwh"]);
                double? age = Number(freshness["ageSeconds"]);
                double? threshold = Number(freshness["staleAfterSeconds"]);
                if ((!power.HasValue && !imported.HasValue && !exported.HasValue)
                    || imported < 0 || exported < 0 || !age.HasValue || age < 0
                    || !threshold.HasValue || threshold <= 0) return false;
                if (quality["isSimulated"]?.Type != JTokenType.Boolean) return false;
                string source = Text(quality["source"], "unknown");
                if (!power.HasValue || !imported.HasValue || !exported.HasValue) status = "partial";
                reading = new MeterReading(meter, Text(root["sampleId"]), timestamp,
                    Instant(root["receivedAt"]), power, imported, exported, source,
                    quality.Value<bool>("isSimulated"), status, Text(quality["meterDataset"], "unknown"),
                    age.Value, threshold.Value, fresh == "stale");
                error = null;
                return true;
            }
            catch (Exception ex) when (ex is JsonException || ex is FormatException || ex is OverflowException || ex is ArgumentException)
            {
                // Do not expose arbitrary server JSON or meter identifiers in diagnostics.
                return false;
            }
        }

        public static bool TryPollInterval(string json, out double? seconds)
        {
            seconds = null;
            try
            {
                var root = Root(json);
                var connection = root["connection"] as JObject;
                if (Text(connection?["mode"]) != "rest-polling") return false;
                seconds = Number(connection["recommendedLatestPollSeconds"]);
                if (!seconds.HasValue || seconds <= 0) seconds = null;
                return true;
            }
            catch (Exception ex) when (ex is JsonException || ex is FormatException || ex is OverflowException || ex is ArgumentException)
            {
                return false;
            }
        }
    }
}
