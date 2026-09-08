// Paged placement toolbar (UI_SPEC.md step 3 / v001 frame 1).
// Left/Right flip the panel side, Raise/Lower move the marker 5 cm vertically,
// Nearer/Further move it 5 cm along the ray, Confirm/Cancel end placement.

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeterLens
{
    public class PlacementToolbar : MonoBehaviour
    {
        [Header("Wired by MeterLensSceneBuilder")]
        public TMP_Text instructionText;
        public TMP_Text footnoteText;
        public Button leftButton;
        public Button rightButton;
        public Button raiseButton;
        public Button lowerButton;
        public Button nearerButton;
        public Button furtherButton;
        public Button confirmButton;
        public Button cancelButton;

        public event Action LeftPressed, RightPressed, RaisePressed, LowerPressed, NearerPressed, FurtherPressed, ConfirmPressed, CancelPressed;

        public const string DefaultInstruction = "Point at the meter. Adjust position, then Confirm.";
        public const string RepositionInstruction = "Point at the meter to move the origin. The plate keeps its offset. Confirm or Cancel.";
        public const string NothingToRestore = "Nothing to restore yet. Point at the meter and Confirm.";

        private void Awake()
        {
            Hook(leftButton, () => LeftPressed?.Invoke());
            Hook(rightButton, () => RightPressed?.Invoke());
            Hook(raiseButton, () => RaisePressed?.Invoke());
            Hook(lowerButton, () => LowerPressed?.Invoke());
            Hook(nearerButton, () => NearerPressed?.Invoke());
            Hook(furtherButton, () => FurtherPressed?.Invoke());
            Hook(confirmButton, () => ConfirmPressed?.Invoke());
            Hook(cancelButton, () => CancelPressed?.Invoke());
        }

        private static void Hook(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b != null) b.onClick.AddListener(action);
        }

        public void SetInstruction(string text)
        {
            if (instructionText != null) instructionText.text = text;
        }

        public void SetFootnote(string text)
        {
            if (footnoteText != null) footnoteText.text = text;
        }

        public void Show(Pose pose)
        {
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
