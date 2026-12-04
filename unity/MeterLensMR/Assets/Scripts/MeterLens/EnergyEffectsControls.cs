using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MeterLens
{
    /// <summary>Session-local controls inside the existing ray-interactable world canvas.</summary>
    public sealed class EnergyEffectsControls : MonoBehaviour
    {
        private EnergyPulseSystem _effects;
        private DataConnectionManager _connection;
        private float _nextRefresh;
        private GameObject _overlay, _serverOverlay;
        private TMP_Text _warning, _threshold, _help;
        private TMP_Text _serverAddress, _serverError;
        private string _addressDraft;
        private Button _open, _pulses, _motion, _warningToggle, _minus, _plus, _spike;

        public void Build(EnergyPulseSystem effects, InstrumentPlatePanel surface, DataConnectionManager connection)
        {
            _effects = effects;
            _connection = connection;
            var canvas = surface.canvas.transform;
            float width = surface.IsExpanded ? 900 : 600;
            float footerY = surface.IsExpanded ? 532 : 348;
            float effectsX = surface.IsExpanded ? 604 : 388;
            float effectsW = surface.IsExpanded ? 102 : 68;
            _open = Button(surface.moveButton, canvas, "EnergyEffects", "Effects", effectsX, footerY, effectsW,
                () => { _serverOverlay.SetActive(false); _overlay.SetActive(!_overlay.activeSelf); });
            Button(surface.moveButton, canvas, "ServerSettings", "Server", effectsX + effectsW + 8, footerY,
                surface.IsExpanded ? 102 : 56, ToggleServerSettings);
            _warning = Label(canvas, surface, "HighUsageStatus", 24, surface.IsExpanded ? 69 : 65, width-48, 16, 12);
            _warning.color = MeterLensDesignTokens.StatusStale;

            _overlay = CreateOverlay(surface, "EnergyEffectsMenu");
            float offset = (width-600)/2;
            Label(_overlay.transform, surface, "Heading", 12, 4, width-72, 24, 18).text = "Energy effects · session settings";
            _pulses = Button(surface.moveButton, _overlay.transform, "PulsesToggle", "", offset+12, 36, 168,
                () => effects.SetPulses(!effects.PulsesEnabled));
            _motion = Button(surface.moveButton, _overlay.transform, "ReducedMotionToggle", "", offset+192, 36, 168,
                () => effects.SetReducedMotion(!effects.ReducedMotion));
            _warningToggle = Button(surface.moveButton, _overlay.transform, "WarningToggle", "", offset+372, 36, 168,
                () => effects.SetWarning(!effects.Policy.WarningEnabled));
            _threshold = Label(_overlay.transform, surface, "Threshold", offset+12, 96, 250, 48, 16);
            _minus = Button(surface.moveButton, _overlay.transform, "ThresholdMinus", "−500 W", offset+280, 96, 112,
                () => effects.AdjustThreshold(-500));
            _plus = Button(surface.moveButton, _overlay.transform, "ThresholdPlus", "+500 W", offset+404, 96, 112,
                () => effects.AdjustThreshold(500));
            _spike = Button(surface.moveButton, _overlay.transform, "DemoSpike", "Demo spike", offset+12, 156, 168,
                () => { effects.DemoSpike(); if (effects.SpikePending) _overlay.SetActive(false); });
            _help = Label(_overlay.transform, surface, "DemoHelp", offset+192, 152, 344, 56, 13);
            // Keep the original connection/error explanation accessible, instead of losing it to the Effects button.
            surface.footerHintText.transform.SetParent(_overlay.transform, false);
            Place(surface.footerHintText.rectTransform, 12, 212, width-72, 35);
            surface.footerHintText.fontSize = 12;
            surface.footerHintText.enableAutoSizing = false;
            surface.footerHintText.textWrappingMode = TextWrappingModes.Normal;
            surface.footerHintText.overflowMode = TextOverflowModes.Ellipsis;
            _overlay.SetActive(false);
            BuildServerSettings(surface);
            Refresh();
        }

        private static GameObject CreateOverlay(InstrumentPlatePanel surface, string name)
        {
            var overlay = new GameObject(name, typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(surface.canvas.transform, false);
            Place((RectTransform)overlay.transform, 24, surface.IsExpanded ? 86 : 81,
                surface.IsExpanded ? 852 : 552, surface.IsExpanded ? 430 : 251);
            overlay.transform.localPosition += Vector3.back * 4;
            overlay.GetComponent<Image>().color = MeterLensDesignTokens.SurfacePanel;
            return overlay;
        }

        private void BuildServerSettings(InstrumentPlatePanel surface)
        {
            _serverOverlay = CreateOverlay(surface, "ServerAddressMenu");
            var parent = _serverOverlay.transform;
            float left = surface.IsExpanded ? 162 : 12;
            float top = surface.IsExpanded ? 84 : 0;
            Label(parent, surface, "Heading", left, top + 4, 520, 24, 18).text = "Meter server address";
            _serverAddress = Label(parent, surface, "Address", left, top + 28, 520, 28, 20);
            _serverError = Label(parent, surface, "AddressError", left, top + 216, 520, 30, 14);
            _serverError.color = MeterLensDesignTokens.StatusError;

            const string keys = "123456789.0:";
            for (int i = 0; i < keys.Length; i++)
            {
                char key = keys[i];
                Button(surface.moveButton, parent, "AddressKey" + i, key.ToString(),
                    left + i % 4 * 64, top + 60 + i / 4 * 52, 56, () =>
                    {
                        if (_addressDraft.Length < 21) SetAddressDraft(_addressDraft + key);
                    });
            }
            Button(surface.moveButton, parent, "AddressDelete", "Delete", left + 268, top + 60, 120, () =>
            {
                if (_addressDraft.Length > 0) SetAddressDraft(_addressDraft.Substring(0, _addressDraft.Length - 1));
            });
            Button(surface.moveButton, parent, "AddressClear", "Clear", left + 400, top + 60, 120,
                () => SetAddressDraft(string.Empty));
            Label(parent, surface, "AddressHelp", left + 268, top + 112, 252, 48, 14).text =
                "Enter the PC's IPv4 address.\nDefault port is 3000.";
            Button(surface.moveButton, parent, "AddressConnect", "Connect", left + 268, top + 164, 120, ApplyServerAddress);
            Button(surface.moveButton, parent, "AddressCancel", "Cancel", left + 400, top + 164, 120,
                () => _serverOverlay.SetActive(false));
            _serverOverlay.SetActive(false);
        }

        private void ToggleServerSettings()
        {
            if (_serverOverlay.activeSelf)
            {
                _serverOverlay.SetActive(false);
                return;
            }
            _overlay.SetActive(false);
            var origin = _connection.ServerOrigin;
            SetAddressDraft(origin != null && origin.HostNameType == System.UriHostNameType.IPv4
                ? $"{origin.Host}:{origin.Port}" : string.Empty);
            _serverOverlay.SetActive(true);
        }

        private void SetAddressDraft(string address)
        {
            _addressDraft = address;
            _serverAddress.text = address.Length == 0 ? "e.g. 192.168.1.20:3000" : address;
            _serverError.text = string.Empty;
        }

        private void ApplyServerAddress()
        {
            if (_connection.TryConnectToServer(_addressDraft, out var error)) _serverOverlay.SetActive(false);
            else _serverError.text = error;
        }

        private void LateUpdate()
        {
            if (_effects == null || Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.1f; Refresh();
        }
        private void Refresh()
        {
            _warning.text = _effects.WarningText;
            SetLabel(_open, _overlay.activeSelf ? "Close effects" : "Effects");
            Toggle(_pulses, "Pulses", _effects.PulsesEnabled);
            Toggle(_motion, "Reduced motion", _effects.ReducedMotion);
            Toggle(_warningToggle, "Warning", _effects.Policy.WarningEnabled);
            _threshold.text = $"Import threshold\n{_effects.Policy.ThresholdW:0} W";
            _minus.interactable = _effects.Policy.ThresholdW > 500;
            _plus.interactable = _effects.Policy.ThresholdW < 10000;
            _spike.interactable = _effects.CanDemoSpike;
            _help.text = _effects.SpikePending ? "SIMULATED spike queued\nDemo threshold — not a safety alarm"
                : !_effects.LocalDemo ? "Use Demo, then enable Warning to test. No meter/backend writes."
                : !_effects.Policy.WarningEnabled ? "Enable Warning to test a simulated spike."
                : "3 simulated samples at 125% of threshold. Not a safety alarm.";
        }
        private void OnDisable()
        {
            if (_overlay != null) _overlay.SetActive(false);
            if (_serverOverlay != null) _serverOverlay.SetActive(false);
        }

        private static void Toggle(Button button, string text, bool on)
        {
            SetLabel(button, text + "\n" + (on ? "On" : "Off"));
            var border = button.transform.Find("Border")?.GetComponent<Image>();
            if (border != null) border.color = on ? MeterLensDesignTokens.FocusRing : MeterLensDesignTokens.BorderStructural;
        }
        private static void SetLabel(Button button, string text)
        { button.GetComponentInChildren<TMP_Text>(true).text = text; }

        private static Button Button(Button source, Transform parent, string name, string text,
            float x, float y, float width, UnityAction action)
        {
            var button = Instantiate(source, parent); button.name = name;
            button.onClick = new Button.ButtonClickedEvent(); button.onClick.AddListener(action);
            Place((RectTransform)button.transform, x, y, width, 48);
            button.interactable = true;
            var navigation = button.navigation; navigation.mode = Navigation.Mode.None; button.navigation = navigation;
            var colours = button.colors; colours.disabledColor = new Color(0.4f,0.4f,0.4f,1); button.colors = colours;
            var label = button.GetComponentInChildren<TMP_Text>(true);
            Place(label.rectTransform, 4, 0, width-8, 48);
            label.fontSize = 14; label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.Normal; label.overflowMode = TextOverflowModes.Ellipsis;
            label.color = MeterLensDesignTokens.TextPrimary;
            label.text = text;
            return button;
        }
        private static TMP_Text Label(Transform parent, InstrumentPlatePanel surface, string name,
            float x, float y, float width, float height, float size)
        {
            var label = Instantiate(surface.directionText, parent); label.name = name;
            Place(label.rectTransform, x, y, width, height);
            label.fontSize = size; label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.Normal; label.overflowMode = TextOverflowModes.Ellipsis;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.color = MeterLensDesignTokens.TextPrimary; label.raycastTarget = false; label.text = "";
            return label;
        }
        public static TMP_Text CreateMarkerLabel(Transform marker, InstrumentPlatePanel surface)
        {
            var go = new GameObject("MeterHighUsageLabel", typeof(RectTransform), typeof(Canvas), typeof(Image));
            go.transform.SetParent(marker, false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1
                | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            ((RectTransform)go.transform).sizeDelta = new Vector2(300, 44);
            go.transform.localScale = Vector3.one * 0.001f;
            go.GetComponent<Image>().color = MeterLensDesignTokens.SurfacePanel;
            go.GetComponent<Image>().raycastTarget = false;
            var label = Label(go.transform, surface, "Warning", 8, 0, 284, 44, 14);
            label.alignment = TextAlignmentOptions.Center; label.color = MeterLensDesignTokens.StatusStale;
            go.SetActive(false); return label;
        }
        private static void Place(RectTransform r, float x, float y, float width, float height)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0,1);
            r.anchoredPosition = new Vector2(x,-y); r.sizeDelta = new Vector2(width,height);
            var p = r.localPosition; r.localPosition = new Vector3(p.x,p.y,0);
        }
    }
}
