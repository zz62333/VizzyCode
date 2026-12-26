namespace Assets.Scripts.Vizzy
{
    using Assets.Scripts.Vizzy.CodeUi;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    // This HUD belongs to the flight scene, independently of the optional flight computer.
    internal sealed class RuntimeErrorPanel : MonoBehaviour
    {
        private RectTransform card;
        private TMP_Text title, detail;
        private RuntimeError current;
        private bool collapsed;
        private float refreshAt;

        internal static void Notify(RuntimeError error, bool isNew)
        {
            var flight = ModApi.Common.Game.Instance?.FlightScene?.GameObject;
            if (flight == null) return;
            var panel = flight.GetComponent<RuntimeErrorPanel>() ?? flight.AddComponent<RuntimeErrorPanel>();
            panel.Present(error, isNew);
        }

        internal void Present(RuntimeError error, bool isNew)
        {
            if (card == null) Build();
            if (isNew || current == null)
            {
                card.gameObject.SetActive(true);
                collapsed = false;
            }
            if (!card.gameObject.activeSelf) return;
            if (current == error && Time.unscaledTime < refreshAt) return;
            current = error;
            Refresh();
        }

        private void Build()
        {
            var root = UiFactory.CreateRect("VZCode Runtime", transform);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scale = root.gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1366f, 768f);
            scale.matchWidthOrHeight = 0.5f;
            root.gameObject.AddComponent<GraphicRaycaster>();

            card = UiFactory.CreateImage(root, "Runtime Error", VsCodeTheme.EditorBackground).rectTransform;
            card.anchorMin = card.anchorMax = card.pivot = Vector2.up;
            card.anchoredPosition = new Vector2(20f, -86f);
            var button = UiFactory.CreateButton(card, "Toggle", "", VsCodeTheme.UiFont, 15f,
                VsCodeTheme.Hex("#722E2A"), VsCodeTheme.Hex("#8F3833"), VsCodeTheme.TextBright,
                () => { collapsed = !collapsed; Refresh(); });
            var header = (RectTransform)button.transform;
            header.anchorMin = Vector2.up;
            header.offsetMin = new Vector2(0f, -34f);
            header.offsetMax = new Vector2(-34f, 0f);
            var close = UiFactory.CreateButton(card, "Dismiss", "×", VsCodeTheme.UiFont, 16f,
                VsCodeTheme.Hex("#722E2A"), VsCodeTheme.Hex("#A1260D"), VsCodeTheme.TextBright,
                () => card.gameObject.SetActive(false));
            var closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = Vector2.one;
            closeRect.offsetMin = new Vector2(-34f, -34f);
            closeRect.offsetMax = Vector2.zero;
            title = button.GetComponentInChildren<TMP_Text>();
            title.alignment = TextAlignmentOptions.Left;
            title.richText = false;
            title.overflowMode = TextOverflowModes.Ellipsis;
            title.fontSizeMax = 15f;
            detail = UiFactory.CreateText(card, "Reason", "", VsCodeTheme.UiFont,
                16f, VsCodeTheme.TextBright, TextAlignmentOptions.TopLeft, false);
            detail.rectTransform.offsetMin = new Vector2(12f, 8f);
            detail.rectTransform.offsetMax = new Vector2(-12f, -42f);
            detail.richText = false;
            detail.enableWordWrapping = true;
            detail.overflowMode = TextOverflowModes.Ellipsis;
        }

        private void Refresh()
        {
            refreshAt = Time.unscaledTime + 0.5f;
            title.text = (collapsed ? "+  " : "−  ") + L.T("运行时错误", "Runtime error") +
                "    " + current.Location + (current.Count > 1 ? "   ×" + current.Count : "");
            detail.text = current.Reason;
            detail.gameObject.SetActive(!collapsed);
            card.sizeDelta = new Vector2(478f, collapsed ? 34f :
                52f + Mathf.Clamp(detail.GetPreferredValues(current.Reason, 454f, 1000f).y, 25f, 120f));
        }
    }
}
