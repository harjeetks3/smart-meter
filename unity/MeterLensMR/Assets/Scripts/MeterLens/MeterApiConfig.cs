using System;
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

        public bool TryBaseUri(out Uri uri)
        {
            uri = null;
            if (!Uri.TryCreate(baseUrl?.Trim(), UriKind.Absolute, out var parsed)
                || (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)
                || !string.IsNullOrEmpty(parsed.UserInfo) || !string.IsNullOrEmpty(parsed.Query)
                || !string.IsNullOrEmpty(parsed.Fragment) || parsed.AbsolutePath != "/") return false;
            uri = parsed;
            return true;
        }
    }
}
