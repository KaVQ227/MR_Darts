using UnityEngine;

namespace DartsMR
{
    public enum DartsMenuAction
    {
        Replay, Recalibrate, SetFloor, CycleAdjustment, Quit, Settings, StartOrResume
    }

    public sealed class DartsMenuButton : MonoBehaviour
    {
        public DartsMenuAction action;
        public TextMesh label;
        public Renderer surface;
        public Color normalColor = new Color(0.07f, 0.13f, 0.18f);
        public Color hoverColor = new Color(0.08f, 0.52f, 0.58f);
        private bool highlighted;

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
            label.gameObject.SetActive(visible);
        }

        public void SetHighlighted(bool value)
        {
            if (highlighted == value || surface == null)
                return;
            highlighted = value;
            surface.sharedMaterial.color = value ? hoverColor : normalColor;
        }
    }
}
