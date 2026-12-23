using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Il2Cpp;
using MelonLoader;

namespace PvzRhMods
{
    /// <summary>
    /// 从大花园带出去参战的植物，结算后应该回到花园原来的格子，而不是留在仓库。
    /// 开局前记录这些卡的 id/坐标；LevelEnd 结束后若它们被游戏移出花园（inGraden=false），把花园状态和坐标补回去。
    /// </summary>
    internal static class GardenReturn
    {
        private sealed class Record
        {
            public long Id;
            public PlantType Type;
            public int Col;
            public int Row;
        }

        private static readonly List<Record> Pending = new List<Record>();
        private static readonly HashSet<int> PreRunCards = new HashSet<int>();

        public static void Capture()
        {
            Pending.Clear();
            PreRunCards.Clear();
            try
            {
                var cards = TreasureData.treasureCards;
                if (cards == null) return;
                PresetStore.EnsureCardIds();
                foreach (var c in cards)
                {
                    if (c == null) continue;
                    PreRunCards.Add(RuntimeHelpers.GetHashCode(c));
                    if (!c.inGraden || !c.equiped) continue;
                    Pending.Add(new Record
                    {
                        Id = c.id,
                        Type = c.thePlantType,
                        Col = c.theColumn,
                        Row = c.theRow,
                    });
                }
                if (Pending.Count > 0)
                {
                    MelonLogger.Msg($"[PvzRhMods] 花园出征：记录 {Pending.Count} 张带出参战的花园植物，结算后送回原格");
                }
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 记录花园出征植物失败: " + e);
            }
        }

        public static void RestoreAfterLevelEnd()
        {
            if (Pending.Count == 0) return;
            try
            {
                var cards = TreasureData.treasureCards;
                var tm = TreasureManager.Instance;
                var all = new List<TreasureCardData>();
                if (cards != null)
                {
                    foreach (var c in cards)
                    {
                        if (c != null) all.Add(c);
                    }
                }
                if (tm != null && tm.cardData != null)
                {
                    foreach (var c in tm.cardData)
                    {
                        if (c != null && !all.Contains(c)) all.Add(c);
                    }
                }
                if (all.Count == 0)
                {
                    MelonLogger.Msg("[PvzRhMods] 花园结算：结算列表为空，无法恢复出征植物");
                    Pending.Clear();
                    PreRunCards.Clear();
                    return;
                }

                int restored = 0;
                int missing = 0;
                int remapped = 0;
                var claimed = new HashSet<int>();
                foreach (var rec in Pending)
                {
                    TreasureCardData target = null;
                    int targetHash = 0;

                    // 1) 先按 id 找。id 还在时最准确。
                    if (rec.Id > 0)
                    {
                        for (int i = 0; i < all.Count; i++)
                        {
                            var c = all[i];
                            if (c == null || c.id != rec.Id) continue;
                            int h = RuntimeHelpers.GetHashCode(c);
                            if (claimed.Contains(h)) continue;
                            target = c;
                            targetHash = h;
                            break;
                        }
                    }

                    // 2) 游戏结算时会把参战卡重新创建（新对象 id=0），旧 id 找不到；
                    //    这时按植物类型从“开局前不存在的新卡”里找，优先 id=0 / 未种植的。
                    if (target == null)
                    {
                        int bestScore = int.MinValue;
                        for (int i = 0; i < all.Count; i++)
                        {
                            var c = all[i];
                            if (c == null || c.thePlantType != rec.Type) continue;
                            int h = RuntimeHelpers.GetHashCode(c);
                            if (claimed.Contains(h)) continue;
                            int score = 0;
                            if (!PreRunCards.Contains(h)) score += 500;
                            if (c.id == 0) score += 200;
                            if (!c.inGraden) score += 100;
                            if (c.theColumn == rec.Col && c.theRow == rec.Row) score += 50;
                            if (score > bestScore)
                            {
                                bestScore = score;
                                target = c;
                                targetHash = h;
                            }
                        }
                    }

                    if (target == null)
                    {
                        missing++;
                        continue;
                    }

                    target.inGraden = true;
                    target.theColumn = rec.Col;
                    target.theRow = rec.Row;
                    // 新对象的 id 会被游戏清成 0；把原 id 写回去，预设才能继续认得这张花园卡。
                    if (rec.Id > 0 && (target.id == 0 || target.id == rec.Id))
                    {
                        target.id = rec.Id;
                        remapped++;
                    }
                    if (cards != null && !cards.Contains(target)) cards.Add(target);
                    claimed.Add(targetHash);
                    restored++;
                }

                if (restored > 0 || missing > 0)
                {
                    MelonLogger.Msg($"[PvzRhMods] 花园结算：已把 {restored} 张出征植物送回花园原格" +
                        (remapped > 0 ? $"，恢复 {remapped} 张卡的预设 id" : "") +
                        (missing > 0 ? $"，{missing} 张在结算列表里找不到" : ""));
                }
                if (restored > 0) SaveInfo.Instance?.SavePlayerData();
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 恢复花园出征植物失败: " + e);
            }
            finally
            {
                Pending.Clear();
                PreRunCards.Clear();
            }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(StartGameBtn), "OnMouseUp")]
    internal static class GardenReturnCapturePatch
    {
        private static void Prefix()
        {
            try { GardenReturn.Capture(); }
            catch (Exception e) { MelonLogger.Error("[PvzRhMods] GardenReturn capture failed: " + e); }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(TreasureData), "LevelEnd")]
    internal static class GardenReturnLevelEndPatch
    {
        private static void Finalizer()
        {
            try { GardenReturn.RestoreAfterLevelEnd(); }
            catch (Exception e) { MelonLogger.Error("[PvzRhMods] GardenReturn restore failed: " + e); }
        }
    }
}
