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
        private const string AutoHoldName = "PvzRhAutoHold";
        private const string ThresholdName = "PvzRhThreshold";
        private const string MinusName = "PvzRhMinus5";
        private const string PlusName = "PvzRhPlus5";

        private static Toggle _autoToggle;
        private static TMP_Text _thresholdText;

        public static void Inject(OptionMenu menu)
        {
            if (menu == null) return;
            var content = menu.transform.Find("ToggleView/Viewport/Content");
            if (content == null)
            {
                MelonLogger.Error("[PvzRhMods] 设置页 Content 没找到，跳过注入");
                return;
            }
            if (content.Find(AutoHoldName) != null) return;

            var template = content.GetChild(0);

            var autoRow = Clone(template, content, AutoHoldName);
            _autoToggle = autoRow.GetComponent<Toggle>();
            if (_autoToggle != null) _autoToggle.isOn = Config.AutoHoldEnabled.Value;
            SetLabel(autoRow, "自动坚守（剩余时间到阈值时自动撤离）");

            var thresholdRow = Clone(template, content, ThresholdName);
            MakePassive(thresholdRow);
            _thresholdText = LabelOf(thresholdRow);
            RefreshThresholdText();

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
            if (_autoToggle == null) return;
            bool value = _autoToggle.isOn;
            if (Config.AutoHoldEnabled.Value != value)
            {
                Config.AutoHoldEnabled.Value = value;
                MelonPreferences.Save();
                MelonLogger.Msg("[PvzRhMods] 自动坚守 -> " + value);
            }
        }

        private static void OnMinus()
        {
            ChangeThreshold(-5);
        }

        private static void OnPlus()
        {
            ChangeThreshold(5);
        }

        private static void ChangeThreshold(int delta)
        {
            int v = Config.AutoHoldThresholdSeconds.Value + delta;
            v = Math.Clamp(v, 5, 3599);
            Config.AutoHoldThresholdSeconds.Value = v;
            MelonPreferences.Save();
            RefreshThresholdText();
            MelonLogger.Msg("[PvzRhMods] 自动坚守阈值 -> " + v + "s");
        }

        private static void RefreshThresholdText()
        {
            if (_thresholdText == null) return;
            int v = Math.Clamp(Config.AutoHoldThresholdSeconds.Value, 5, 3599);
            _thresholdText.text = $"自动坚守阈值：{v / 60}:{v % 60:00}";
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
