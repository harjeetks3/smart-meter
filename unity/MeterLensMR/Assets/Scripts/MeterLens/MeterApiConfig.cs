using System;
using System.Globalization;
using System.Net;
using UnityEngine;

namespace MeterLens
{
    [CreateAssetMenu(fileName = "MeterApiConfig", menuName = "MeterLens/API Configuration")]
    public sealed class MeterApiConfig : ScriptableObject
    {
        [Tooltip("Server origin only, e.g. http://192.168.1.20:3000. No credentials or /api suffix.")]
        public string baseUrl = "";
        public bool startInDemo;
        [Range(1, 300)] public float fallbackPollSeconds = 3;
        [Range(1, 60)] public int timeoutSeconds = 10;
        [Range(1, 300)] public float maximumRetrySeconds = 30;

        public bool TryBaseUri(out Uri uri) => TryBaseUri(baseUrl, out uri);

        public static bool TryBaseUri(string address, out Uri uri)
        {
            uri = null;
            if (!Uri.TryCreate(address?.Trim(), UriKind.Absolute, out var parsed)
                || (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)
                || string.IsNullOrEmpty(parsed.Host) || !string.IsNullOrEmpty(parsed.UserInfo) || !string.IsNullOrEmpty(parsed.Query)
                || !string.IsNullOrEmpty(parsed.Fragment) || parsed.AbsolutePath != "/") return false;
            uri = parsed;
            return true;
        }

        public static bool TryLanOrigin(string address, out Uri uri)
        {
            uri = null;
            if (string.IsNullOrWhiteSpace(address)) return false;
            var parts = address.Trim().Split(':');
            int port = 3000;
            if (parts.Length > 2 || (parts.Length == 2
                && (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out port)
                    || port < 1 || port > 65535))) return false;

            var octets = parts[0].Split('.');
            if (octets.Length != 4) return false;
            var bytes = new byte[4];
            for (int i = 0; i < bytes.Length; i++)
            {
                if (!byte.TryParse(octets[i], NumberStyles.None, CultureInfo.InvariantCulture, out bytes[i])) return false;
            }

            var ip = new IPAddress(bytes);
            if (ip.Equals(IPAddress.Any)) return false;
            uri = new UriBuilder(Uri.UriSchemeHttp, ip.ToString(), port).Uri;
            return true;
        }
    }
}
