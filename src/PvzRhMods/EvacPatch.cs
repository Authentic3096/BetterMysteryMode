using System;
using Il2Cpp;
using Il2CppTMPro;
using MelonLoader;

namespace PvzRhMods
{
    /// <summary>
    /// 高难度（炼狱/进化/命运）撤离菜单：原生逻辑是“按钮1=丢包撤离，按钮2 由 Random 决定任务/坚守”。
    /// 这里在 Start 之后固定为“按钮1=任务撤离，按钮2=坚守撤离”，两个选项同时存在、不再随机。
    /// 低难度（简单/困难）保持原样（常规撤离 / 丢包撤离）。
    /// 说明：为了在原菜单仅有的两个选项槽里同时放下任务与坚守，高难度下不再显示丢包撤离。
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(TreasureEvacuateMenu), "Start")]
    internal static class EvacPatch
    {
        private static void Postfix(TreasureEvacuateMenu __instance)
        {
            try
            {
                if (__instance == null) return;
                if (TreasureData.difficulty < TreasureDifficulty.Hell) return;

                __instance.taskType1 = TreasureTask.TaskType.MissionEvacuate;
                __instance.taskType2 = TreasureTask.TaskType.ClosesEvacuate;
                SetTexts(__instance.eva1Text, "任务撤离");
                SetTexts(__instance.eva2Text, "坚守撤离");
                MelonLogger.Msg("[PvzRhMods] 高难度撤离菜单：任务撤离 / 坚守撤离 同时可选（固定顺序）");
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] EvacPatch 失败: " + e);
            }
        }

        private static void SetTexts(Il2CppSystem.Collections.Generic.List<TextMeshProUGUI> list, string text)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var label = list[i];
                if (label != null) label.text = text;
            }
        }
    }
}
