using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace MeterLens
{
    /// <summary>Read-only latest polling. Never contacts ingestion, Firebase or history routes.</summary>
    public sealed class DataConnectionManager : MonoBehaviour
    {
        private const string ServerAddressKey = "MeterLens.ServerAddress";

        [SerializeField] private MeterApiConfig config;
        public MeterApiConfig Config => config;
        public Uri ServerOrigin => _serverOverride ?? (config != null && config.TryBaseUri(out var origin) ? origin : null);
        public bool IsDemo { get; private set; }
        public int SourceSessionVersion { get; private set; }
        public float PollSeconds { get; private set; } = 3;
        public bool CapabilitiesAvailable { get; private set; }
        public MeterConnectionSnapshot Current { get; private set; }
        public event Action<MeterConnectionSnapshot> StateChanged;
        public event Action<MeterReading> NewReading;

        private MeterReadingSession _session = new MeterReadingSession();
        private SimulatedMeterFixture _fixture;
        private Coroutine _poll;
        private UnityWebRequest _request;
        private Uri _baseUri;
        private Uri _serverOverride;
        private bool _initialized, _paused, _capabilitiesAttempted;
        private double _nextDisplay;
        private int _generation;

        public void Initialize(SimulatedMeterFixture fixture)
        {
            if (_initialized) return;
            _initialized = true;
            _fixture = fixture;
            MeterApiConfig.TryBaseUri(PlayerPrefs.GetString(ServerAddressKey), out _serverOverride);
            if (config != null && config.startInDemo) UseDemo(); else UseLive();
        }

        public bool TryConnectToServer(string address, out string error)
        {
            if (config == null)
            {
                error = "Connection configuration unavailable";
                return false;
            }
            if (!MeterApiConfig.TryLanOrigin(address, out var origin))
            {
                error = "Enter the server IPv4 address and optional port";
                return false;
            }
            if (Application.platform == RuntimePlatform.Android && origin.IsLoopback)
            {
                error = "Use the server PC's LAN address";
                return false;
            }

            _serverOverride = origin;
            PlayerPrefs.SetString(ServerAddressKey, origin.GetLeftPart(UriPartial.Authority));
            PlayerPrefs.Save();
            UseLive();
            error = null;
            return true;
        }

        public void ToggleSource() { if (IsDemo) UseLive(); else UseDemo(); }

        public void UseDemo()
        {
            SourceSessionVersion++;
            StopRequests();
            IsDemo = true;
            Current = _fixture != null
                ? new MeterConnectionSnapshot(MeterConnectionState.Simulated, _fixture.ToReading(), null, "No live source", true)
                : new MeterConnectionSnapshot(MeterConnectionState.Invalid, null, null, "Demo fixture unavailable", true);
            StateChanged?.Invoke(Current);
        }

        public void UseLive()
        {
            SourceSessionVersion++;
            StopRequests();
            IsDemo = false;
            _baseUri = ServerOrigin;
            _session = new MeterReadingSession();
            CapabilitiesAvailable = false;
            _capabilitiesAttempted = false;
            PollSeconds = config != null ? SafeSeconds(config.fallbackPollSeconds, 3) : 3;
            if (config == null || _baseUri == null)
            {
                _session.Fail(MeterConnectionState.Invalid, "Open Server to enter the API address");
                Publish();
                return;
            }
            if (Application.platform == RuntimePlatform.Android && _baseUri.IsLoopback)
            {
                _baseUri = null;
                _session.Fail(MeterConnectionState.Invalid, "Use the PC LAN address, not Quest localhost");
                Publish();
                return;
            }
            Publish();
            ResumeRequests();
        }

        private static float SafeSeconds(double value, float fallback)
        { return double.IsNaN(value) || double.IsInfinity(value) || value <= 0 ? fallback : (float)Math.Max(1, Math.Min(300, value)); }

        private void Update()
        {
            if (!_initialized || IsDemo || _paused || Time.realtimeSinceStartupAsDouble < _nextDisplay) return;
            _nextDisplay = Time.realtimeSinceStartupAsDouble + 1;
            Publish();
        }

        private void Publish()
        {
            if (IsDemo) return;
            Current = _session.Snapshot(Time.realtimeSinceStartupAsDouble);
            StateChanged?.Invoke(Current);
        }

        private void ResumeRequests()
        {
            if (_initialized && !IsDemo && !_paused && isActiveAndEnabled && _baseUri != null && _poll == null)
                _poll = StartCoroutine(Poll(_generation));
        }

        private void OnEnable() => ResumeRequests();
        private void OnDisable() => StopRequests();
        private void OnDestroy() => StopRequests();
        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            if (paused) StopRequests();
            else { if (_initialized && !IsDemo) Publish(); ResumeRequests(); }
        }

        private void StopRequests()
        {
            _generation++;
            var request = _request;
            _request = null;
            if (request != null) request.Abort();
            if (_poll != null) { StopCoroutine(_poll); _poll = null; }
            request?.Dispose();
        }

        private IEnumerator Get(string route, Action<long, bool, string> completed)
        {
            using (var request = UnityWebRequest.Get(new Uri(_baseUri, route)))
            {
                _request = request;
                request.timeout = Mathf.Clamp(config.timeoutSeconds, 1, 60);
                request.redirectLimit = 0;
                request.SetRequestHeader("Accept", "application/json");
                request.SetRequestHeader("Cache-Control", "no-cache");
                UnityWebRequestAsyncOperation operation = null;
                try { operation = request.SendWebRequest(); }
                catch (InvalidOperationException) { /* e.g. platform transport policy; report, then retry */ }
                if (operation == null)
                {
                    _request = null;
                    completed(0, false, null);
                    yield break;
                }
                yield return operation;
                string body = request.downloadHandler?.text;
                _request = null;
                completed(request.responseCode, request.result == UnityWebRequest.Result.Success, body);
            }
        }

        private IEnumerator Poll(int generation)
        {
            // One attempt per explicit Live session, not per latest poll or app resume.
            if (!_capabilitiesAttempted)
            {
                _capabilitiesAttempted = true;
                yield return Get("/api/v1/capabilities", (code, ok, body) =>
                {
                    if (generation != _generation) return;
                    if (ok && MeterApiParser.TryPollInterval(body, out var recommendation))
                    {
                        CapabilitiesAvailable = true;
                        if (recommendation.HasValue) PollSeconds = SafeSeconds(recommendation.Value, PollSeconds);
                    }
                });
            }
            if (generation != _generation) yield break;
            int failures = 0;
            while (generation == _generation)
            {
                bool successful = false;
                yield return Get("/api/v1/readings/latest", (code, ok, body) =>
                {
                    if (generation != _generation) return;
                    MeterReading newReading = null;
                    if (code == 404)
                    {
                        successful = true;
                        _session.Fail(MeterConnectionState.Empty, "No meter readings yet");
                    }
                    else if (!ok)
                        _session.Fail(MeterConnectionState.Offline, code > 0 ? $"API HTTP {code}; retrying" : "Connection failed; retrying");
                    else if (!MeterApiParser.TryReading(body, out var reading, out var error))
                        _session.Fail(MeterConnectionState.Invalid, error);
                    else
                    {
                        successful = true;
                        bool isNew = _session.Accept(reading, Time.realtimeSinceStartupAsDouble);
                        if (isNew) newReading = reading;
                    }
                    Publish();
                    // A state listener may switch sources or disable the component.
                    if (generation == _generation && newReading != null) NewReading?.Invoke(newReading);
                });
                if (generation != _generation) yield break;
                failures = successful ? 0 : Math.Min(failures + 1, 8);
                float maximum = Math.Max(PollSeconds, SafeSeconds(config.maximumRetrySeconds, 30));
                float delay = successful ? PollSeconds : Math.Min(maximum, PollSeconds * Mathf.Pow(2, failures - 1));
                yield return new WaitForSecondsRealtime(delay);
            }
        }
    }
}
