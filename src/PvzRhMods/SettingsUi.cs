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
        private const string MinusName = "PvzRhMinus5";
        private const string PlusName = "PvzRhPlus5";

        private static Toggle _autoToggle;
        private static TMP_Text _marginText;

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

            var autoRow = Clone(template, content, AutoEvacName);
            _autoToggle = autoRow.GetComponent<Toggle>();
            if (_autoToggle != null) _autoToggle.isOn = Config.AutoEvacuateEnabled.Value;
            SetLabel(autoRow, "自动常规撤离和坚守撤离");

            var marginRow = Clone(template, content, MarginName);
            MakePassive(marginRow);
            _marginText = LabelOf(marginRow);
            RefreshMarginText();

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
            if (Config.AutoEvacuateEnabled.Value != value)
            {
                Config.AutoEvacuateEnabled.Value = value;
                MelonPreferences.Save();
                MelonLogger.Msg("[PvzRhMods] 自动常规撤离和坚守撤离 -> " + value);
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
