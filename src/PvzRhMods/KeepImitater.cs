using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;

namespace PvzRhMods
{
    internal static class ImitaterUtil
    {
        public static bool IsImitater(PlantType type)
        {
            return type == PlantType.Imitater || type == PlantType.DiamondImitater;
        }
    }

    internal static class LevelEndState
    {
        [ThreadStatic] public static bool InLevelEnd;
    }

    /// <summary>
    /// 结算时 TreasureData.LevelEnd 按品质从高到低回仓，仓库满时先丢低品质。
    /// 在 LevelEnd 执行期间把模仿者的品质临时视为最高（6，高于红卡 5），让它优先回仓。
    /// 只在 LevelEnd 内生效，不会改变卡面/售价；LevelEnd 结束后恢复。
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(TreasureData), "LevelEnd")]
    internal static class LevelEndSortPatch
    {
        private static void Prefix()
        {
            LevelEndState.InLevelEnd = true;
        }

        private static void Finalizer()
        {
            LevelEndState.InLevelEnd = false;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(TreasureData), "GetCardLevel")]
    internal static class GetCardLevelKeepImitaterPatch
    {
        private static bool Prefix(PlantType thePlantType, ref CardLevel __result)
        {
            if (!LevelEndState.InLevelEnd || !Config.KeepImitaterEnabled.Value) return true;
            if (!ImitaterUtil.IsImitater(thePlantType)) return true;
            __result = (CardLevel)6;
            return false;
        }
    }

    /// <summary>
    /// 现有“按品质卖光”入口是 TreasureWarehouseMenu.FastSell(string)。
    /// 绿色批量出售时若开启“保留模仿者”，跳过模仿者（手动单卖不拦）。
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(TreasureWarehouseMenu), "FastSell")]
    internal static class FastSellGreenKeepImitaterPatch
    {
        private static bool Prefix(TreasureWarehouseMenu __instance, string str)
        {
            try
            {
                if (!Config.KeepImitaterEnabled.Value) return true;
                if (!Enum.TryParse<CardLevel>(str, true, out var level)) return true;
                if (level != CardLevel.Green) return true;

                SellHelper.SellQualities(__instance, new[] { CardLevel.Green }, skipImitater: true);
                return false;
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] FastSell keep-imitater patch failed: " + e);
                return true;
            }
        }
    }

    internal static class SellHelper
    {
        public static void SellQualities(TreasureWarehouseMenu menu, IEnumerable<CardLevel> qualities, bool skipImitater)
        {
            if (menu == null || menu.cards == null) return;
            var wanted = new HashSet<CardLevel>(qualities);
            var snapshot = new List<TreasureCard>(menu.cards.Count);
            for (int i = 0; i < menu.cards.Count; i++) snapshot.Add(menu.cards[i]);
            int sold = 0;
            foreach (var card in snapshot)
            {
                if (card == null) continue;
                var level = TreasureData.GetCardLevel(card.PlantType);
                if (!wanted.Contains(level)) continue;
                if (skipImitater && ImitaterUtil.IsImitater(card.PlantType)) continue;
                card.Sell();
                sold++;
            }
            if (sold > 0)
            {
                SaveInfo.Instance?.SavePlayerData();
                MelonLogger.Msg($"[PvzRhMods] 批量卖出 {sold} 张");
            }
        }

        public static void SellAllNonRed(TreasureWarehouseMenu menu)
        {
            if (menu == null || menu.cards == null) return;
            var snapshot = new List<TreasureCard>(menu.cards.Count);
            for (int i = 0; i < menu.cards.Count; i++) snapshot.Add(menu.cards[i]);
            bool keepImitater = Config.KeepImitaterEnabled.Value;
            int sold = 0;
            foreach (var card in snapshot)
            {
                if (card == null) continue;
                if (TreasureData.GetCardLevel(card.PlantType) == CardLevel.Red) continue;
                if (keepImitater && ImitaterUtil.IsImitater(card.PlantType)) continue;
                card.Sell();
                sold++;
            }
            if (sold > 0)
            {
                SaveInfo.Instance?.SavePlayerData();
                MelonLogger.Msg($"[PvzRhMods] 卖出所有非红色植物 {sold} 张");
            }
        }
    }
}
