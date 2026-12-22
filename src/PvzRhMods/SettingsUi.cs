using System;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PvzRhMods
{
    internal static class SettingsUi
    {
        private const string AutoEvacName = "PvzRhAutoEvac";
        private const string MarginName = "PvzRhMargin";
        private const string KeepSeedName = "PvzRhKeepSeed";
        private const string KeepImitaterName = "PvzRhKeepImitater";
        private const string MinusName = "PvzRhMinus5";
        private const string PlusName = "PvzRhPlus5";

        private static Toggle _autoToggle;
        private static TMP_Text _marginText;
        private static Toggle _keepSeedToggle;
        private static Toggle _keepImitaterToggle;

        public static void Inject(OptionMenu menu)
        {
            if (menu == null) return;
            var content = menu.transform.Find("ToggleView/Viewport/Content");
            if (content == null)
            {
                MelonLogger.Error("[PvzRhMods] 设置页 Content 没找到，跳过注入");
                return;
            }
            if (content.Find(AutoEvacName) != null) return;

            var template = content.GetChild(0);
            float dividerWidth = 1400f;

            // 原版是两列 GridLayoutGroup。两列里插“横跨两列的分割线”会与列填充顺序打架，
            // 所以改成单栏：整页原生设置 + mod 设置都从一列往下排，分割线自然横贯整行。
            var grid = content.GetComponent<GridLayoutGroup>();
            if (grid != null)
            {
                dividerWidth = grid.cellSize.x * 2f + grid.spacing.x;
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 1;
                grid.cellSize = new Vector2(dividerWidth, grid.cellSize.y);
                grid.spacing = new Vector2(0f, grid.spacing.y);
                MelonLogger.Msg($"[PvzRhMods] 设置页改为单栏，行宽 {dividerWidth}");
            }
            AddDivider(content, template, dividerWidth);

            var autoRow = Clone(template, content, AutoEvacName);
            _autoToggle = autoRow.GetComponent<Toggle>();
            if (_autoToggle != null) _autoToggle.isOn = Config.AutoEvacuateEnabled.Value;
            SetLabel(autoRow, "自动常规撤离和坚守撤离");

            var marginRow = Clone(template, content, MarginName);
            MakePassive(marginRow);
            _marginText = LabelOf(marginRow);
            RefreshMarginText();

            var keepSeedRow = Clone(template, content, KeepSeedName);
            _keepSeedToggle = keepSeedRow.GetComponent<Toggle>();
            if (_keepSeedToggle != null) _keepSeedToggle.isOn = Config.KeepSeedEnabled.Value;
            SetLabel(keepSeedRow, "留种选项");

            var keepImitaterRow = Clone(template, content, KeepImitaterName);
            _keepImitaterToggle = keepImitaterRow.GetComponent<Toggle>();
            if (_keepImitaterToggle != null) _keepImitaterToggle.isOn = Config.KeepImitaterEnabled.Value;
            SetLabel(keepImitaterRow, "保留模仿者");

            var minusRow = Clone(template, content, MinusName);
            HideCheckbox(minusRow);
            SetLabel(minusRow, "- 5 秒");
            AddClick(minusRow, DelegateSupport.ConvertDelegate<UnityAction<bool>>(new Action<bool>(_ => OnMinus())));

            var plusRow = Clone(template, content, PlusName);
            HideCheckbox(plusRow);
            SetLabel(plusRow, "+ 5 秒");
            AddClick(plusRow, DelegateSupport.ConvertDelegate<UnityAction<bool>>(new Action<bool>(_ => OnPlus())));

            MelonLogger.Msg("[PvzRhMods] 设置页注入完成");
        }

        public static void Sync()
        {
            SyncToggle(_autoToggle, Config.AutoEvacuateEnabled, "自动常规撤离和坚守撤离");
            SyncToggle(_keepSeedToggle, Config.KeepSeedEnabled, "留种选项");
            SyncToggle(_keepImitaterToggle, Config.KeepImitaterEnabled, "保留模仿者");
        }

        private static void SyncToggle(Toggle toggle, MelonPreferences_Entry<bool> entry, string label)
        {
            if (toggle == null) return;
            bool value = toggle.isOn;
            if (entry.Value != value)
            {
                entry.Value = value;
                MelonPreferences.Save();
                MelonLogger.Msg("[PvzRhMods] " + label + " -> " + value);
            }
        }

        private static void AddDivider(Transform content, Transform template, float width)
        {
            var left = Clone(template, content, "PvzRhDivider");
            MakePassive(left);
            SetLabel(left, "");

            var background = left.Find("Background");
            if (background != null)
            {
                var line = UnityEngine.Object.Instantiate(background.gameObject, left);
                line.name = "PvzRhDividerLine";
                var rt = line.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0f, 0.5f);
                    rt.anchorMax = new Vector2(0f, 0.5f);
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.anchoredPosition = new Vector2(0f, 0f);
                    rt.sizeDelta = new Vector2(width, 4f);
                }
                var check = line.transform.Find("Checkmark");
                if (check != null) check.gameObject.SetActive(false);
                var img = line.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = null;
                    img.color = new Color(0.22f, 0.14f, 0.06f, 0.9f);
                    img.raycastTarget = false;
                }
                line.gameObject.SetActive(true);
            }
        }

        private static void OnMinus() => ChangeMargin(-5);

        private static void OnPlus() => ChangeMargin(5);

        private static void ChangeMargin(int delta)
        {
            int v = Config.AutoEvacuateMarginSeconds.Value + delta;
            v = Math.Clamp(v, 0, 600);
            Config.AutoEvacuateMarginSeconds.Value = v;
            MelonPreferences.Save();
            RefreshMarginText();
            MelonLogger.Msg("[PvzRhMods] 冗余时间 -> " + v + "s");
        }

        private static void RefreshMarginText()
        {
            if (_marginText == null) return;
            int v = Math.Clamp(Config.AutoEvacuateMarginSeconds.Value, 0, 600);
            _marginText.text = $"冗余时间：{v} 秒";
        }

        private static Transform Clone(Transform template, Transform parent, string name)
        {
            var go = UnityEngine.Object.Instantiate(template.gameObject, parent);
            go.name = name;
            return go.transform;
        }

        private static TMP_Text LabelOf(Transform row)
        {
            var label = row.Find("Label");
            return label != null ? label.GetComponent<TMP_Text>() : null;
        }

        private static void SetLabel(Transform row, string text)
        {
            var label = LabelOf(row);
            if (label != null) label.text = text;
        }

        private static void MakePassive(Transform row)
        {
            var toggle = row.GetComponent<Toggle>();
            if (toggle != null) toggle.enabled = false;
            HideCheckbox(row);
        }

        private static void HideCheckbox(Transform row)
        {
            var bg = row.Find("Background");
            if (bg != null) bg.gameObject.SetActive(false);
        }

        private static void AddClick(Transform row, UnityAction<bool> action)
        {
            var go = row.gameObject;
            // 克隆行原本没有 Image；透明 Image 只负责接收点击（射线命中后冒泡给同物体上的 Toggle）。
            var image = go.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;

            var toggle = row.GetComponent<Toggle>();
            if (toggle == null)
            {
                MelonLogger.Error("[PvzRhMods] 步进行缺少 Toggle，无法绑定点击: " + row.name);
                return;
            }
            toggle.onValueChanged.AddListener(action);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(OptionMenu), "Start")]
    internal static class OptionMenuStartPatch
    {
        private static void Postfix(OptionMenu __instance)
        {
            try { SettingsUi.Inject(__instance); }
            catch (Exception e) { MelonLogger.Error("[PvzRhMods] 设置页注入失败: " + e); }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(OptionMenu), "Update")]
    internal static class OptionMenuUpdatePatch
    {
        private static void Postfix()
        {
            try { SettingsUi.Sync(); }
            catch (Exception e) { MelonLogger.Error("[PvzRhMods] 设置页同步失败: " + e); }
        }
    }
}
