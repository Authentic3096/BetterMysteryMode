using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PvzRhMods
{
    /// <summary>
    /// 仓库“批量出售”品质勾选面板。
    /// 面板本体是实例化原版 OptionMenu 预制体得到的，只是把原版设置开关的前 6 行改成了
    /// 白/绿/蓝/紫/金/红 品质勾选，所以复选框材质与设置页完全一致。
    /// </summary>
    internal static class SellPanel
    {
        private static readonly string[] QualityNames = { "白", "绿", "蓝", "紫", "金", "红" };
        private static GameObject _panel;
        private static TreasureWarehouseMenu _menu;
        private static readonly Toggle[] Toggles = new Toggle[6];
        private static readonly List<GameObject> HiddenSiblings = new List<GameObject>();
        private static Transform _confirmButton;
        private static Transform _confirmParent;
        private static int _confirmIndex;
        private static Vector2 _confirmAnchorMin;
        private static Vector2 _confirmAnchorMax;
        private static Vector2 _confirmPivot;
        private static Vector2 _confirmPosition;
        private static Vector2 _confirmSize;
        private static Vector3 _confirmScale;
        private static bool _confirmAttached;
        private static bool _restoreScheduled;
        private static Transform _bottomBarTop;
        private static Transform _batchButton;
        private static Transform _nonRedButton;
        private static readonly List<GameObject> HiddenBottomButtons = new List<GameObject>();

        public static bool IsOpen => _panel != null && _panel.activeSelf;

        public static void Toggle(TreasureWarehouseMenu menu)
        {
            if (_panel != null && _panel.activeSelf)
            {
                Close();
                return;
            }
            Open(menu);
        }

        public static void Open(TreasureWarehouseMenu menu)
        {
            if (menu == null) return;
            _menu = menu;
            if (_panel == null || _panel.transform.parent != menu.transform)
            {
                Create(menu);
            }
            if (_panel == null) return;
            if (_restoreScheduled)
            {
                _restoreScheduled = false;
                RestoreNow();
            }
            else
            {
                RestoreWarehouseSiblings();
            }
            for (int i = 0; i < Toggles.Length; i++)
            {
                if (Toggles[i] != null) Toggles[i].isOn = false;
            }
            PrepareBottomBar(menu);
            _panel.SetActive(true);
            _panel.transform.SetAsLastSibling();
            HideWarehouseSiblings();
            if (_bottomBarTop != null)
            {
                _bottomBarTop.gameObject.SetActive(true);
                if (_bottomBarTop == _batchButton || _bottomBarTop == _nonRedButton)
                {
                    if (_batchButton != null)
                    {
                        _batchButton.gameObject.SetActive(true);
                        _batchButton.SetAsLastSibling();
                    }
                    if (_nonRedButton != null)
                    {
                        _nonRedButton.gameObject.SetActive(true);
                        _nonRedButton.SetAsLastSibling();
                    }
                }
                else
                {
                    _bottomBarTop.SetAsLastSibling();
                }
            }
        }

        public static void Close()
        {
            if (_panel != null) _panel.SetActive(false);
            if (!_restoreScheduled)
            {
                _restoreScheduled = true;
                MelonCoroutines.Start(RestoreAfterFrame());
            }
        }

        private static IEnumerator RestoreAfterFrame()
        {
            yield return null;
            if (!_restoreScheduled) yield break;
            _restoreScheduled = false;
            RestoreNow();
        }

        private static void RestoreNow()
        {
            RestoreWarehouseSiblings();
            RestoreBottomBar();
        }

        private static void HideWarehouseSiblings()
        {
            RestoreWarehouseSiblings();
            if (_panel == null || _panel.transform.parent == null) return;
            var parent = _panel.transform.parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child == _panel.transform) continue;
                if (_bottomBarTop != null && child == _bottomBarTop) continue;
                if (_batchButton != null && child == _batchButton) continue;
                if (_nonRedButton != null && child == _nonRedButton) continue;
                if (!child.gameObject.activeSelf) continue;
                HiddenSiblings.Add(child.gameObject);
                child.gameObject.SetActive(false);
            }
        }

        private static void RestoreWarehouseSiblings()
        {
            for (int i = 0; i < HiddenSiblings.Count; i++)
            {
                var go = HiddenSiblings[i];
                if (go != null) go.SetActive(true);
            }
            HiddenSiblings.Clear();
        }

        public static void SellNonRed()
        {
            var menu = _menu ?? TreasureWarehouseMenu.Instance;
            if (menu == null) return;
            SellHelper.SellAllNonRed(menu);
            Refresh(menu);
        }

        private static void SellSelected()
        {
            var menu = _menu ?? TreasureWarehouseMenu.Instance;
            if (menu == null) return;
            var levels = new List<CardLevel>();
            for (int i = 0; i < Toggles.Length; i++)
            {
                if (Toggles[i] != null && Toggles[i].isOn) levels.Add((CardLevel)i);
            }
            if (levels.Count == 0)
            {
                MelonLogger.Msg("[PvzRhMods] 未勾选品质，关闭批量出售面板");
                Close();
                return;
            }
            SellHelper.SellQualities(menu, levels, Config.KeepImitaterEnabled.Value);
            Refresh(menu);
            Close();
        }

        private static void Create(TreasureWarehouseMenu menu)
        {
            try
            {
                var loader = GameAPP.UIManager;
                if (loader == null) { MelonLogger.Error("[PvzRhMods] UIManager 为空"); return; }
                if (!loader.UIPrefabs.ContainsKey(UIType.OptionMenu))
                {
                    MelonLogger.Error("[PvzRhMods] UIPrefabs 里没有 OptionMenu 预制体，批量出售面板无法创建");
                    return;
                }
                var prefab = loader.UIPrefabs[UIType.OptionMenu];
                var go = UnityEngine.Object.Instantiate(prefab, menu.transform);
                go.name = "PvzRhSellPanel";
                go.SetActive(false);

                var option = go.GetComponent<OptionMenu>();
                if (option != null) option.enabled = false;

                var rt = go.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }

                var title = go.transform.Find("Background/Name");
                if (title != null) SetText(title, "批量出售");
                var titleShadow = go.transform.Find("Background/Shadow");
                if (titleShadow != null) SetText(titleShadow, "批量出售");

                var goback = go.transform.Find("Goback");
                if (goback != null) goback.gameObject.SetActive(false);
                var nativeButtons = go.transform.Find("Buttons");
                if (nativeButtons != null) nativeButtons.gameObject.SetActive(false);

                var content = go.transform.Find("ToggleView/Viewport/Content");
                if (content == null)
                {
                    MelonLogger.Error("[PvzRhMods] OptionMenu 预制体里找不到 ToggleView/Viewport/Content");
                    UnityEngine.Object.Destroy(go);
                    return;
                }

                for (int i = 0; i < content.childCount; i++)
                {
                    var row = content.GetChild(i);
                    if (i < 6)
                    {
                        row.gameObject.SetActive(true);
                        Toggles[i] = row.GetComponent<Toggle>();
                        if (Toggles[i] != null) Toggles[i].isOn = false;
                        SetAllTexts(row, QualityNames[i]);
                    }
                    else
                    {
                        row.gameObject.SetActive(false);
                    }
                }

                _panel = go;
                _confirmAttached = false;
                _confirmButton = null;
                MelonLogger.Msg("[PvzRhMods] 批量出售面板已创建（OptionMenu 预制体）");
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 创建批量出售面板失败: " + e);
            }
        }

        private static void PrepareBottomBar(TreasureWarehouseMenu menu)
        {
            RestoreBottomBar();
            _batchButton = FindWarehouseButtonByText(menu, "批量出售");
            _nonRedButton = FindWarehouseButtonByText(menu, "出售所有非红卡");
            if (_batchButton == null || _nonRedButton == null)
            {
                MelonLogger.Error("[PvzRhMods] 找不到仓库底部的「批量出售 / 出售所有非红卡」按钮");
                return;
            }

            var rootParent = _panel.transform.parent;
            _bottomBarTop = _batchButton;
            while (_bottomBarTop.parent != null && _bottomBarTop.parent != rootParent)
            {
                _bottomBarTop = _bottomBarTop.parent;
            }
            if (_bottomBarTop.parent == null)
            {
                _bottomBarTop = null;
                MelonLogger.Error("[PvzRhMods] 找不到仓库底部按钮栏");
                return;
            }

            var uis = _bottomBarTop.GetComponentsInChildren<UIButton>(true);
            for (int i = 0; i < uis.Length; i++)
            {
                var ui = uis[i];
                if (ui == null) continue;
                var t = ui.transform;
                if (t == _batchButton || t == _nonRedButton) continue;
                if (_batchButton.IsChildOf(t) || _nonRedButton.IsChildOf(t)) continue;
                if (!t.gameObject.activeSelf) continue;
                HiddenBottomButtons.Add(t.gameObject);
                t.gameObject.SetActive(false);
            }

            SetAllTexts(_batchButton, "确认出售");
            BindButton(_batchButton, SellSelected);
            SetAllTexts(_nonRedButton, "取消");
            BindButton(_nonRedButton, Close);
        }

        private static void RestoreBottomBar()
        {
            for (int i = 0; i < HiddenBottomButtons.Count; i++)
            {
                var go = HiddenBottomButtons[i];
                if (go != null) go.SetActive(true);
            }
            HiddenBottomButtons.Clear();

            if (_batchButton != null)
            {
                SetAllTexts(_batchButton, "批量出售");
                BindButton(_batchButton, () => Toggle(TreasureWarehouseMenu.Instance));
            }
            if (_nonRedButton != null)
            {
                SetAllTexts(_nonRedButton, "出售所有非红卡");
                BindButton(_nonRedButton, SellNonRed);
            }

            _bottomBarTop = null;
            _batchButton = null;
            _nonRedButton = null;
        }

        private static void AttachConfirmButton(TreasureWarehouseMenu menu)
        {
            if (_confirmAttached && _confirmButton != null) return;
            _confirmAttached = false;
            _confirmButton = FindWarehouseButtonByText(menu, "批量出售");
            if (_confirmButton == null)
            {
                MelonLogger.Error("[PvzRhMods] 仓库里找不到「批量出售」按钮");
                return;
            }
            _confirmParent = _confirmButton.parent;
            _confirmIndex = _confirmButton.GetSiblingIndex();
            var rt = _confirmButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                _confirmAnchorMin = rt.anchorMin;
                _confirmAnchorMax = rt.anchorMax;
                _confirmPivot = rt.pivot;
                _confirmPosition = rt.anchoredPosition;
                _confirmSize = rt.sizeDelta;
            }
            _confirmScale = _confirmButton.localScale;
            _confirmButton.SetParent(_panel.transform, false);
            if (rt != null)
            {
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-18f, 18f);
                rt.sizeDelta = _confirmSize;
            }
            _confirmButton.localScale = _confirmScale;
            SetAllTexts(_confirmButton, "出售所选");
            BindButton(_confirmButton, SellSelected);
            _confirmButton.SetAsLastSibling();
            _confirmAttached = true;
        }

        private static void RestoreConfirmButton()
        {
            if (!_confirmAttached || _confirmButton == null || _confirmParent == null)
            {
                _confirmAttached = false;
                _confirmButton = null;
                return;
            }

            var rt = _confirmButton.GetComponent<RectTransform>();
            _confirmButton.SetParent(_confirmParent, false);
            if (rt != null)
            {
                rt.anchorMin = _confirmAnchorMin;
                rt.anchorMax = _confirmAnchorMax;
                rt.pivot = _confirmPivot;
                rt.anchoredPosition = _confirmPosition;
                rt.sizeDelta = _confirmSize;
            }
            _confirmButton.localScale = _confirmScale;
            int index = _confirmIndex;
            if (index < 0) index = 0;
            if (index > _confirmParent.childCount - 1) index = _confirmParent.childCount - 1;
            _confirmButton.SetSiblingIndex(index);
            SetAllTexts(_confirmButton, "批量出售");
            BindButton(_confirmButton, () => Toggle(TreasureWarehouseMenu.Instance));
            _confirmAttached = false;
            _confirmButton = null;
        }

        private static Transform FindWarehouseButtonByText(TreasureWarehouseMenu menu, string label)
        {
            if (menu == null) return null;
            var texts = menu.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t == null) continue;
                if (!(t.text ?? "").Contains(label)) continue;
                Transform cur = t.transform;
                while (cur != null)
                {
                    if (cur.GetComponent<UIButton>() != null) return cur;
                    cur = cur.parent;
                }
            }
            return null;
        }

        private static Transform FindWarehouseButton(TreasureWarehouseMenu menu)
        {
            var texts = menu.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t == null) continue;
                string label = t.text ?? "";
                if (!label.Contains("上一页") && !label.Contains("下一页") && !label.Contains("返回菜单")) continue;
                Transform cur = t.transform;
                while (cur != null)
                {
                    if (cur.GetComponent<UIButton>() != null) return cur;
                    cur = cur.parent;
                }
            }
            var uis = menu.GetComponentsInChildren<UIButton>(true);
            return uis.Length > 0 ? uis[0].transform : null;
        }

        private static void AddClonedButton(Transform template, Transform panel, string text, Action action)
        {
            var clone = UnityEngine.Object.Instantiate(template.gameObject, panel);
            clone.name = "PvzRhSellButton_" + text;
            var rt = clone.GetComponent<RectTransform>();
            if (rt != null)
            {
                Vector2 size = rt.sizeDelta;
                if (size.x < 50f || size.y < 20f) size = new Vector2(240f, 80f);
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-18f, 18f);
                rt.sizeDelta = size;
            }
            SetButtonLabel(clone.transform, text);
            BindButton(clone.transform, action);
            clone.transform.SetAsLastSibling();
        }

        private static void BindButton(Transform button, Action action)
        {
            // 原版菜单按钮可能同时挂了多套点击组件（UIButton / TheButton / UGUI Button）。
            // 只清一个会留下原版“返回上一级”监听，导致点自己的按钮时菜单也被退出。
            var uis = button.GetComponentsInChildren<UIButton>(true);
            for (int i = 0; i < uis.Length; i++)
            {
                if (uis[i] != null) uis[i].clickEvent.RemoveAllListeners();
            }
            var tbs = button.GetComponentsInChildren<TheButton>(true);
            for (int i = 0; i < tbs.Length; i++)
            {
                if (tbs[i] != null) tbs[i].theEvent.RemoveAllListeners();
            }
            var stds = button.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < stds.Length; i++)
            {
                if (stds[i] != null) stds[i].onClick.RemoveAllListeners();
            }

            if (uis.Length > 0)
            {
                uis[0].clickEvent.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(action));
                return;
            }
            if (tbs.Length > 0)
            {
                tbs[0].theEvent.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(action));
                return;
            }
            if (stds.Length > 0)
            {
                stds[0].onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(action));
                return;
            }
            MelonLogger.Error("[PvzRhMods] 面板按钮上没有 UIButton/TheButton/Button: " + button.name);
        }

        private static void Refresh(TreasureWarehouseMenu menu)
        {
            try
            {
                var method = typeof(TreasureWarehouseMenu).GetMethod("InitCards",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                method?.Invoke(menu, null);
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 仓库刷新失败（重新打开仓库可刷新）: " + e);
            }
        }

        private static void SetText(Transform target, string text)
        {
            var tmp = target.GetComponent<TMP_Text>();
            if (tmp != null) tmp.text = text;
        }

        private static void SetAllTexts(Transform root, string text)
        {
            var texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null) texts[i].text = text;
            }
        }

        /// <summary>
        /// 原版 OptionMenu 的开发者按钮通常有“绿色主文字 + 黑色说明文字”两层。
        /// 这里只保留绿色主文字并改字，隐藏说明文字，避免出现两份“出售所选”。
        /// </summary>
        private static void SetButtonLabel(Transform root, string text)
        {
            var texts = root.GetComponentsInChildren<TMP_Text>(true);
            TMP_Text main = null;
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t == null) continue;
                var c = t.color;
                if (c.g > 0.45f && c.g > c.r + 0.12f && c.g > c.b + 0.12f)
                {
                    main = t;
                    break;
                }
            }
            if (main == null && texts.Length > 0) main = texts[0];
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t == null) continue;
                if (t == main)
                {
                    t.text = text;
                    t.gameObject.SetActive(true);
                }
                else
                {
                    t.gameObject.SetActive(false);
                }
            }
        }
    }

    internal static class WarehouseBottomButtons
    {
        public static void Replace(TreasureWarehouseMenu menu)
        {
            if (menu == null) return;
            SellPanel.Close();
            var texts = menu.GetComponentsInChildren<TMP_Text>(true);
            var handled = new HashSet<int>();
            for (int i = 0; i < texts.Length; i++)
            {
                var tmp = texts[i];
                if (tmp == null) continue;
                string label = tmp.text ?? "";
                bool green = label.Contains("一键出售绿卡");
                bool white = label.Contains("一键出售白卡");
                if (!green && !white) continue;

                var click = FindClickTarget(tmp.transform);
                if (click == null) continue;
                if (!handled.Add(click.Id)) continue;

                string newText = green ? "批量出售" : "出售所有非红卡";
                SetTexts(click.Root, newText);
                Bind(click.Root, click.UI, click.TB, green ? (Action)OnBatch : OnSellNonRed);
            }
        }

        private static void OnBatch()
        {
            SellPanel.Toggle(TreasureWarehouseMenu.Instance);
        }

        public static void EnsureBound(TreasureWarehouseMenu menu)
        {
            if (menu == null || SellPanel.IsOpen) return;
            // 仓库刷新/翻页也可能重建底部按钮；面板关闭时把当前按钮重新绑回 mod 功能。
            var batch = FindButtonByText(menu, "批量出售");
            if (batch != null) Bind(batch.Root, batch.UI, batch.TB, OnBatch);
            var nonRed = FindButtonByText(menu, "出售所有非红卡");
            if (nonRed != null) Bind(nonRed.Root, nonRed.UI, nonRed.TB, OnSellNonRed);
        }

        private static ClickTarget FindButtonByText(TreasureWarehouseMenu menu, string label)
        {
            var texts = menu.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t == null) continue;
                if (!(t.text ?? "").Contains(label)) continue;
                var click = FindClickTarget(t.transform);
                if (click != null) return click;
            }
            return null;
        }

        private static void OnSellNonRed()
        {
            SellPanel.SellNonRed();
        }

        private sealed class ClickTarget
        {
            public int Id;
            public Transform Root;
            public UIButton UI;
            public TheButton TB;
        }

        private static ClickTarget FindClickTarget(Transform start)
        {
            Transform cur = start;
            while (cur != null)
            {
                var ui = cur.GetComponent<UIButton>();
                if (ui != null)
                {
                    return new ClickTarget { Id = ui.GetInstanceID(), Root = cur, UI = ui };
                }
                var tb = cur.GetComponent<TheButton>();
                if (tb != null)
                {
                    return new ClickTarget { Id = tb.GetInstanceID(), Root = cur, TB = tb };
                }
                cur = cur.parent;
            }
            return null;
        }

        private static void Bind(Transform root, UIButton ui, TheButton tb, Action action)
        {
            if (ui != null)
            {
                ui.clickEvent.RemoveAllListeners();
                ui.clickEvent.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(action));
                return;
            }
            if (tb != null)
            {
                tb.theEvent.RemoveAllListeners();
                tb.theEvent.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(action));
            }
        }

        private static void SetTexts(Transform root, string text)
        {
            var texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null) texts[i].text = text;
            }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(TreasureWarehouseMenu), "Start")]
    internal static class WarehouseStartReplaceButtonsPatch
    {
        private static void Postfix(TreasureWarehouseMenu __instance)
        {
            try { WarehouseBottomButtons.Replace(__instance); }
            catch (Exception e) { MelonLogger.Error("[PvzRhMods] 替换仓库底部按钮失败: " + e); }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(TreasureWarehouseMenu), "InitCards")]
    internal static class WarehouseInitCardsRebindPatch
    {
        private static void Postfix(TreasureWarehouseMenu __instance)
        {
            try { WarehouseBottomButtons.EnsureBound(__instance); }
            catch (Exception e) { MelonLogger.Error("[PvzRhMods] 重新绑定仓库按钮失败: " + e); }
        }
    }
}
