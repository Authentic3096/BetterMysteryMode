using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;

namespace PvzRhMods
{
    internal static class PresetUi
    {
        private const string ArmamentMarker = "    预设：";

        public static void AppendLabel(TreasureEquipmentMenu menu)
        {
            if (menu == null || menu.armament == null) return;
            try
            {
                string text = menu.armament.text ?? "";
                int idx = text.IndexOf(ArmamentMarker, StringComparison.Ordinal);
                if (idx >= 0) text = text.Substring(0, idx);
                menu.armament.text = text + ArmamentMarker + PresetStore.Selected + "（按1-6切换）";
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 更新配装预设文本失败: " + e);
            }
        }

        public static void UpdateEquipment()
        {
            if (PresetStore.IsApplying) return;
            var menu = TreasureEquipmentMenu.Instance;
            if (menu == null || menu.gameObject == null || !menu.gameObject.activeInHierarchy) return;

            int chosen = 0;
            for (int i = 1; i <= 6; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + (i - 1)) || Input.GetKeyDown(KeyCode.Keypad1 + (i - 1)))
                {
                    chosen = i;
                    break;
                }
            }
            if (chosen == 0 || chosen == PresetStore.Selected) return;

            PresetStore.SetSelected(chosen);
            PresetStore.ApplyLoadout(chosen);
            PresetStore.IsApplying = true;
            try
            {
                menu.UpdateCards();
            }
            finally
            {
                PresetStore.IsApplying = false;
            }
            AppendLabel(menu);
        }
    }

    internal static class PresetConfirmUi
    {
        private static TreasureConfirmMenu _menu;
        private static TMP_Text _label;
        private static TMP_Text _templateText;

        public static bool IsEnterType(ConfirmType type)
        {
            return type == ConfirmType.EnterNormal || type == ConfirmType.EnterHard ||
                   type == ConfirmType.EnterHell || type == ConfirmType.EnterUpgrade ||
                   type == ConfirmType.EnterFate;
        }

        public static void Cleanup()
        {
            try
            {
                if (_label != null) UnityEngine.Object.Destroy(_label.gameObject);
            }
            catch { }
            _label = null;
            _templateText = null;
        }

        public static void OnStart(TreasureConfirmMenu menu)
        {
            try
            {
                if (menu == null || !IsEnterType(menu.confirmType)) return;
                PresetStore.EnsureInitializedFromCurrent();
                _menu = menu;
                Cleanup();

                var desc = menu.description;
                if (desc != null)
                {
                    float best = -1f;
                    for (int i = 0; i < desc.Count; i++)
                    {
                        var t = desc[i];
                        if (t == null) continue;
                        float brightness = t.color.r + t.color.g + t.color.b;
                        if (brightness > best)
                        {
                            best = brightness;
                            _templateText = t;
                        }
                    }
                }

                if (_templateText != null)
                {
                    Transform parent = menu.transform;
                    var root = menu.transform.root;
                    if (root != null && root.GetComponent<RectTransform>() != null) parent = root;
                    var go = UnityEngine.Object.Instantiate(_templateText.gameObject, parent);
                    go.name = "PvzRhPresetLabel";
                    _label = go.GetComponent<TMP_Text>();
                    if (_label == null) _label = go.GetComponentInChildren<TMP_Text>(true);
                    if (_label != null)
                    {
                        var all = go.GetComponentsInChildren<TMP_Text>(true);
                        for (int i = 0; i < all.Length; i++)
                        {
                            if (all[i] != null && all[i] != _label) all[i].enabled = false;
                        }
                        _label.fontSize = 32f;
                        _label.alignment = TextAlignmentOptions.Center;
                        _label.color = Color.white;
                        var rt = go.GetComponent<RectTransform>();
                        if (rt != null)
                        {
                            rt.anchorMin = new Vector2(0.5f, 0f);
                            rt.anchorMax = new Vector2(0.5f, 0f);
                            rt.pivot = new Vector2(0.5f, 0f);
                            rt.anchoredPosition = new Vector2(0f, 180f);
                            rt.sizeDelta = new Vector2(800f, 56f);
                            rt.localScale = Vector3.one;
                        }
                        go.transform.SetAsLastSibling();
                    }
                }
                UpdateText();
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 初始化预设选择文字失败: " + e);
            }
        }

        public static void Update()
        {
            if (_menu == null)
            {
                if (_label != null) Cleanup();
                return;
            }
            try
            {
                if (!_menu.gameObject.activeInHierarchy)
                {
                    Cleanup();
                    _menu = null;
                    return;
                }
            }
            catch
            {
                Cleanup();
                _menu = null;
                return;
            }

            int chosen = 0;
            for (int i = 1; i <= 6; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + (i - 1)) || Input.GetKeyDown(KeyCode.Keypad1 + (i - 1)))
                {
                    chosen = i;
                    break;
                }
            }
            if (chosen > 0 && chosen != PresetStore.Selected)
            {
                PresetStore.SetSelected(chosen);
                UpdateText();
            }
        }

        private static void UpdateText()
        {
            if (_label != null)
            {
                _label.text = "出战预设：" + PresetStore.Selected + "（按 1-6 切换）";
            }
        }

        public static void ApplyOnConfirm(TreasureConfirmMenu menu)
        {
            if (menu == null || !IsEnterType(menu.confirmType)) return;
            PresetStore.EnsureInitializedFromCurrent();
            PresetStore.ApplyLoadout(PresetStore.Selected);
        }

    }

    [HarmonyLib.HarmonyPatch(typeof(TreasureEquipmentMenu), "Awake")]
    internal static class PresetEquipmentAwakePatch
    {
        private static void Prefix()
        {
            try
            {
                PresetStore.EnsureInitializedFromCurrent();
                PresetStore.EnsureCardIds();
                PresetStore.ApplyLoadout(PresetStore.Selected);
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 配装预设初始化失败: " + e);
            }
        }

        private static void Postfix(TreasureEquipmentMenu __instance)
        {
            PresetUi.AppendLabel(__instance);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(TreasureEquipmentMenu), "UpdateCards")]
    internal static class PresetEquipmentUpdateCardsPatch
    {
        private static void Postfix(TreasureEquipmentMenu __instance)
        {
            try
            {
                if (!PresetStore.IsApplying) PresetStore.CaptureCurrentLoadout();
                PresetUi.AppendLabel(__instance);
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 配装预设保存失败: " + e);
            }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(TreasureConfirmMenu), "Start")]
    internal static class PresetConfirmStartPatch
    {
        private static void Postfix(TreasureConfirmMenu __instance)
        {
            PresetConfirmUi.OnStart(__instance);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(TreasureConfirmMenu), "Confirm")]
    internal static class PresetConfirmApplyPatch
    {
        private static void Prefix(TreasureConfirmMenu __instance)
        {
            try
            {
                PresetConfirmUi.ApplyOnConfirm(__instance);
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 应用出战预设失败: " + e);
            }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(SeedLibrary), "SetTreasureCards")]
    internal static class PresetSeedScreenPatch
    {
        private static void Postfix()
        {
            try
            {
                var inst = SeedLibrary.Instance;
                var board = inst != null ? inst.board : null;
                if (board != null && !board.boardTag.isTreasure) return;
                PresetStore.SignalMysterySeedScreen();
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 应用预设词条失败（选卡界面）: " + e);
            }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(StartGameBtn), "OnMouseUp")]
    internal static class PresetStartGamePatch
    {
        private static void Prefix()
        {
            try
            {
                PresetStore.CaptureBuffsIfAffordable();
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 保存预设词条失败: " + e);
            }
        }
    }
}

