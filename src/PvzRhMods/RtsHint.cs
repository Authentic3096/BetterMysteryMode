using Il2Cpp;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;

namespace PvzRhMods
{
    internal static class RtsHint
    {
        private static GameObject _hint;

        public static void Create(BigGardenUI ui)
        {
            if (ui == null || ui.moneyText == null) return;
            try
            {
                if (_hint != null) UnityEngine.Object.Destroy(_hint);

                var canvas = ui.GetComponentInParent<Canvas>();
                Transform parent = canvas != null ? canvas.transform : ui.transform;
                var go = UnityEngine.Object.Instantiate(ui.moneyText.gameObject, parent);
                go.name = "PvzRhRtsHint";
                var tmp = go.GetComponent<TMP_Text>();
                if (tmp != null)
                {
                    tmp.text = "RTS视角：F8 或 R 进入/退出，Tab 切换花圃，G 整理花园";
                    tmp.fontSize = 20f;
                    tmp.color = Color.white;
                    tmp.alignment = TextAlignmentOptions.TopLeft;
                }
                var rt = go.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 1f);
                    rt.anchoredPosition = new Vector2(24f, -18f);
                    rt.sizeDelta = new Vector2(760f, 40f);
                }
                go.transform.SetAsLastSibling();
                _hint = go;
            }
            catch (System.Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 创建 RTS 提示文字失败: " + e);
            }
        }

        public static void DestroyHint()
        {
            if (_hint != null)
            {
                UnityEngine.Object.Destroy(_hint);
                _hint = null;
            }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(BigGardenUI), "Awake")]
    internal static class BigGardenAwakeRtsHintPatch
    {
        private static void Postfix(BigGardenUI __instance)
        {
            RtsHint.Create(__instance);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(BigGardenUI), "QuitGarden")]
    internal static class BigGardenQuitRtsHintPatch
    {
        private static void Postfix()
        {
            RtsHint.DestroyHint();
        }
    }
}
