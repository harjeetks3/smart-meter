using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeterLens
{
    /// <summary>Prefab recipe: reuse the tested native plate/input prefab, relayout only its clone.</summary>
    public sealed class ExpandedGraphPanel : MonoBehaviour
    {
        [SerializeField] private InstrumentPlatePanel template;
        public InstrumentPlatePanel Surface { get; private set; }
        public Button Previous { get; private set; }
        public Button Next { get; private set; }
        public TMP_Text Inspection { get; private set; }
        public bool IsTransitioning { get; private set; }
        private Mesh _mesh;

        public void Build(InstrumentPlatePanel fallback)
        {
            if (Surface != null) return;
            Surface = Instantiate(template != null ? template : fallback, transform);
            Surface.name = "ExpandedInstrumentPlate";
            Surface.GraphManaged = true;
            Surface.SetExpandedGeometry();
            _mesh = MeterLensMeshes.RoundedBox(0.90f, 0.60f, Surface.Thickness, Surface.CornerRadius, 8);
            Surface.plateRenderer.GetComponent<MeshFilter>().sharedMesh = _mesh;
            var rail = Surface.railRenderer.transform;
            rail.localPosition = new Vector3(0, 0.30f - MeterLensDesignTokens.RailHeight / 2, rail.localPosition.z);
            var c = (RectTransform)Surface.canvas.transform;
            c.sizeDelta = new Vector2(900, 600);
            Surface.canvas.GetComponent<BoxCollider>().size = new Vector3(900, 600, 2);
            Place(Surface.titleText.rectTransform, 24, 40, 130, 28);
            Place((RectTransform)Surface.sourceBadgeText.transform.parent, 170, 42, 280, 24);
            Place(Surface.sourceBadgeText.rectTransform, 0, 0, 280, 24);
            Place(Surface.statusDot.rectTransform, 482, 48, 12, 12);
            Place(Surface.statusText.rectTransform, 510, 40, 366, 28);
            Place((RectTransform)Surface.ribbonText.transform.parent, 780, -10, 96, 20);
            Place(Surface.powerLabelText.rectTransform, 24, 86, 260, 22);
            Place(Surface.powerValueText.rectTransform, 24, 114, 180, 48);
            Place(Surface.powerUnitText.rectTransform, 214, 114, 60, 44);
            Place(Surface.directionText.rectTransform, 310, 124, 530, 26);
            Surface.importValueText.transform.parent.gameObject.SetActive(false);
            Surface.exportValueText.transform.parent.gameObject.SetActive(false);
            var card = (RectTransform)Surface.sparkline.transform.parent;
            Place(card, 24, 184, 852, 292);
            Place(Surface.sparkline.rectTransform, 86, 24, 748, 196);
            // Plot sits 2 mm proud of the card. Depth is decoration, never a third data axis.
            var plotPos = Surface.sparkline.transform.localPosition;
            Surface.sparkline.transform.localPosition = new Vector3(plotPos.x, plotPos.y, -2);
            Place(Surface.sparkTopLabel.rectTransform, 4, 18, 72, 24);
            Place(Surface.sparkZeroLabel.rectTransform, 4, 202, 72, 24);
            Surface.sparkTopLabel.fontSize = Surface.sparkZeroLabel.fontSize = 15;
            Place(Surface.sparkLabelText.rectTransform, 16, 252, 380, 24);
            Place(Surface.sparkRangeText.rectTransform, 400, 252, 435, 24);
            Surface.sparkLabelText.fontSize = Surface.sparkRangeText.fontSize = 15;
            Place((RectTransform)Surface.expandButton.transform, 24, 532, 230, 48);
            ButtonLabel(Surface.expandButton, "Return to meter panel");
            Place((RectTransform)Surface.moveButton.transform, 266, 532, 100, 48);
            Previous = CopyButton(Surface.repositionButton, c, "PreviousSample", "Previous", 378);
            Next = CopyButton(Surface.repositionButton, c, "NextSample", "Next", 490);
            Surface.repositionButton.gameObject.SetActive(false);
            Place((RectTransform)Surface.menuButton.transform, 828, 532, 48, 48);
            Place(Surface.footerHintText.rectTransform, 604, 532, 212, 48);
            Surface.footerHintText.fontSize = 12;
            Inspection = Instantiate(Surface.directionText, c);
            Inspection.name = "SampleInspection";
            Place(Inspection.rectTransform, 24, 486, 852, 28);
            Inspection.fontSize = 16;
            Inspection.text = "Select the plot, or use Previous / Next";
            Surface.sparkline.raycastTarget = true;
            Surface.SetPreview(false);
        }

        public void Reveal(bool reducedMotion)
        {
            gameObject.SetActive(true);
            Surface.gameObject.SetActive(true);
            StopAllCoroutines();
            if (reducedMotion) { IsTransitioning = false; Surface.canvasGroup.alpha = 1; Surface.SetInteractionEnabled(true); }
            else StartCoroutine(Fade());
        }

        private IEnumerator Fade()
        {
            IsTransitioning = true; Surface.SetInteractionEnabled(false);
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < 0.16f)
            { Surface.canvasGroup.alpha = Mathf.Clamp01((Time.unscaledTime-start)/0.16f); yield return null; }
            Surface.canvasGroup.alpha = 1; Surface.SetInteractionEnabled(true); IsTransitioning = false;
        }

        private void OnDisable() { StopAllCoroutines(); IsTransitioning = false; }
        private void OnDestroy() { if (_mesh != null) Destroy(_mesh); }

        private static Button CopyButton(Button source, Transform parent, string name, string label, float x)
        {
            var button = Instantiate(source, parent); button.name = name;
            button.onClick = new Button.ButtonClickedEvent();
            var colors = button.colors;
            colors.disabledColor = new Color(0.4f,0.4f,0.4f,1);
            button.colors = colors;
            Place((RectTransform)button.transform, x, 532, 100, 48);
            ButtonLabel(button, label); return button;
        }
        private static void ButtonLabel(Button button, string text)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.text = text; label.color = MeterLensDesignTokens.TextPrimary;
            Place(label.rectTransform, 0, 0, ((RectTransform)button.transform).sizeDelta.x, 48);
        }
        private static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w,h);
        }
    }
}
