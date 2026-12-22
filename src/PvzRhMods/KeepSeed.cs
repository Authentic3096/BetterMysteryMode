using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace PvzRhMods
{
    /// <summary>
    /// 留种：对局中，配置带入的卡如果剩余耐久只够再种一次（按当前难度单次扣除量判断），
    /// 就从种子栏自动退回战斗内背包。卡仍在 TreasureManager.cardData 中，不会丢；
    /// 不是把 data 删掉，也不改耐久。
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(CardUI), "Update")]
    internal static class KeepSeedPatch
    {
        private static readonly Dictionary<int, float> LastAttempt = new Dictionary<int, float>();
        private static readonly HashSet<int> Logged = new HashSet<int>();

        private static void Postfix(CardUI __instance)
        {
            try
            {
                if (!Config.KeepSeedEnabled.Value) return;
                if (__instance == null || __instance.data == null) return;

                int cost = CostForDifficulty();
                if (cost <= 0) return; // Fate 难度不扣耐久
                if (__instance.Durability <= 0 || __instance.Durability > cost) return;

                var ui = InGameUI.Instance;
                if (ui == null) return;
                var slots = ui.CardSlotManager;
                if (slots == null || !slots.ContainsCard(__instance)) return;

                int id = __instance.GetInstanceID();
                float now = Time.unscaledTime;
                if (LastAttempt.TryGetValue(id, out float last) && now - last < 0.5f) return;
                LastAttempt[id] = now;

                bool ok = ui.RemoveCardFromBank(__instance, true);
                if (ok && Logged.Add(id))
                {
                    MelonLogger.Msg($"[PvzRhMods] 留种：剩余耐久 {__instance.Durability}，已放回战斗内背包（{__instance.data.thePlantType}）");
                }
            }
            catch (System.Exception e)
            {
                MelonLogger.Error("[PvzRhMods] KeepSeed failed: " + e);
            }
        }

        private static int CostForDifficulty()
        {
            switch (TreasureData.difficulty)
            {
                case TreasureDifficulty.Normal: return 1;
                case TreasureDifficulty.Hard: return 2;
                case TreasureDifficulty.Hell: return 3;
                case TreasureDifficulty.Upgrade: return 4;
                default: return 0; // Fate：不扣耐久
            }
        }
    }
}
