namespace Assets.Scripts.Vizzy
{
    using Assets.Scripts.Vizzy.CodeUi;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    public partial class CustomExpressionDialog
    {
        private Button _runtimeTab;
        private RectTransform _runtimePage;
        private TMP_Text _runtimeBadge;
        private int _runtimeVersion = -1;
        private float _nextRuntimeRefresh;

        private void RefreshRuntimeBadge()
        {
            _runtimeVersion = RuntimeErrors.Version;
            _nextRuntimeRefresh = Time.unscaledTime + 0.5f;
            int count = RuntimeErrors.History.Count;
            _runtimeBadge.text = L.T("运行错误", "Runtime") + " " + count;
            _runtimeBadge.color = count > 0 ? VsCodeTheme.StatusError : VsCodeTheme.TextBright;
            if (_runtimePage.gameObject.activeInHierarchy) ShowRuntimeErrors();
        }

        private void ShowRuntimeErrors()
        {
            for (int i = _runtimePage.childCount - 1; i >= 0; i--)
            {
                var child = _runtimePage.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            var hint = UiFactory.CreateText(_runtimePage, "History", L.T(
                "本次游戏内的最近 50 条错误。点击记录可定位到未修改的源码。",
                "Last 50 errors this session. Click a row to open the unchanged source."),
                VsCodeTheme.UiFont, 15f, VsCodeTheme.TextDim, TextAlignmentOptions.Left, false);
            PlaceReferenceRow(hint.rectTransform, 54f, 42f);
            hint.rectTransform.offsetMax += Vector2.left * 106f;
            hint.enableWordWrapping = true;
            var clear = UiFactory.CreateButton(_runtimePage, "Clear", L.T("清空", "Clear"),
                VsCodeTheme.UiFont, 12f, VsCodeTheme.StrongBorder, VsCodeTheme.HoverBackground,
                VsCodeTheme.TextBright, () => { RuntimeErrors.Clear(); RefreshRuntimeBadge(); });
            var rect = (RectTransform)clear.transform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-112f, -91f);
            rect.offsetMax = new Vector2(-24f, -59f);
            if (RuntimeErrors.History.Count == 0)
            {
                clear.interactable = false;
                UiFactory.CreateText(_runtimePage, "Empty", L.T("暂无运行时错误", "No runtime errors"),
                    VsCodeTheme.UiFont, 17f, VsCodeTheme.TextDim, TextAlignmentOptions.Center);
                return;
            }

            var list = CreateListViewport(_runtimePage, 100f, 8f, out _);
            float y = 0;
            foreach (var item in RuntimeErrors.History)
            {
                var button = UiFactory.CreateButton(list, "Runtime Error", "", VsCodeTheme.UiFont,
                    14f, VsCodeTheme.SidebarBackground, VsCodeTheme.HoverBackground, VsCodeTheme.TextBright,
                    () =>
                    {
                        var target = FindDefinitionByErrorClass(item.ClassName);
                        if (item.Line <= 0 || target == null ||
                            CSharpExpressionCompiler.RuntimeSourceKey(GetEffectiveCode(target)) != item.SourceKey)
                        {
                            hint.text = L.T("无法定位。请确认行号可用，且当前程序中的源码与报错时一致。",
                                "Check that the line is known and the source matches this program.");
                            return;
                        }
                        CloseReference();
                        JumpToProblem(target, item.Line, 1);
                    });
                var header = button.GetComponentInChildren<TMP_Text>();
                header.text = item.Location + "      " + item.Time.ToString("HH:mm:ss") + "   ×" + item.Count;
                header.alignment = TextAlignmentOptions.Left;
                header.richText = false;
                header.fontSizeMax = 16f;
                header.color = VsCodeTheme.Error;
                header.overflowMode = TextOverflowModes.Ellipsis;
                PlaceReferenceRow(header.rectTransform, 5f, 28f);
                var reason = UiFactory.CreateText(button.transform, "Reason", item.Reason,
                    VsCodeTheme.UiFont, 16f, VsCodeTheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
                reason.richText = false;
                reason.enableWordWrapping = true;
                // Use the minimum workbench width so no messages overlap after a resize.
                float height = 45f + Mathf.Max(24f, reason.GetPreferredValues(item.Reason, 610f, Mathf.Infinity).y);
                PlaceReferenceRow(reason.rectTransform, 33f, height - 38f);
                PlaceReferenceRow((RectTransform)button.transform, y, height);
                y += height + 5f;
            }
            list.sizeDelta = new Vector2(0f, y);
        }
    }
}
