using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace PvzRhMods
{
    /// <summary>
    /// RTS 视角里的“一键整理花园”。
    /// 格子的等级 = 被水壶/杀虫剂/唱片机覆盖的“种类数”（0~3）；肥料单独作为未成熟植物的优先级。
    /// 规则：
    ///   - 未成熟(stage&lt;3)：优先放到有肥料的格子（先选等级低的肥料格，把高等级格留给成熟植物）；
    ///   - 成熟但耐久未满：优先放到等级高的格子；
    ///   - 其余植物：尽量保留原位。
    /// 只会移动/交换 Garden.plants 里的植物对象，不新建、不销毁、不改耐久/装备/坐标以外的数据。
    /// </summary>
    internal static class GardenOrganizer
    {
        // 4 个 14×7 花圃；中央 20×15 大厅/水池不参与。
        private static readonly (int minX, int maxX, int minY, int maxY)[] Beds =
        {
            (29, 42, 5, 11),
            (48, 61, 5, 11),
            (29, 42, -16, -10),
            (48, 61, -16, -10),
        };

        private sealed class PlantInfo
        {
            public BigGardenPlant Plant;
            public int OldCol;
            public int OldRow;
            public PlantType Type;
            public bool Mature;
            public bool NotFull;
            public bool Water;
            public bool InBed;
        }

        private struct Cell
        {
            public int X;
            public int Y;
            public int Tier;
            public bool Fert;
            public bool Water;
        }

        private sealed class Assignment
        {
            public PlantInfo Plant;
            public int Col;
            public int Row;
        }

        public static void Organize(Garden garden)
        {
            if (garden == null) return;
            try
            {
                if (garden.cardOnMouse != null || garden.plantOnMouse != null || garden.propCardOnMouse != null ||
                    garden.toolOnMouse != null || garden.equipmentOnMouse != null)
                {
                    MelonLogger.Msg("[PvzRhMods] 整理花园：当前正拿着/拖着东西，先放下再整理");
                    return;
                }

                var allPlants = new List<PlantInfo>();
                foreach (var kv in garden.plants)
                {
                    var plant = kv.Value;
                    if (plant == null || plant.data == null) continue;
                    int col = plant.data.theColumn;
                    int row = plant.data.theRow;
                    bool water = TypeMgr.IsWaterPlant(plant.data.thePlantType);
                    allPlants.Add(new PlantInfo
                    {
                        Plant = plant,
                        OldCol = col,
                        OldRow = row,
                        Type = plant.data.thePlantType,
                        Mature = plant.stage >= 3,
                        NotFull = plant.data.durability < plant.data.maxDurability,
                        Water = water,
                        InBed = IsInBed(col, row),
                    });
                }
                if (allPlants.Count == 0)
                {
                    MelonLogger.Msg("[PvzRhMods] 整理花园：花园里没有植物");
                    return;
                }

                var equipment = new List<EquipmentData>();
                foreach (var kv in garden.equipments)
                {
                    var ge = kv.Value;
                    if (ge == null || ge.data == null) continue;
                    equipment.Add(ge.data);
                }
                if (equipment.Count == 0)
                {
                    MelonLogger.Msg("[PvzRhMods] 整理花园：当前没有自动设施，跳过（不会移动任何植物）");
                    return;
                }

                var cells = BuildCells(garden, equipment);
                if (cells.Count == 0)
                {
                    MelonLogger.Msg("[PvzRhMods] 整理花园：四个花圃没有可用格子，跳过");
                    return;
                }

                var assignments = new List<Assignment>();
                var inBedPlants = allPlants.Where(p => p.InBed).ToList();
                // 花园外的植物（例如中央大厅里可能有的）保持原位。
                foreach (var p in allPlants.Where(p => !p.InBed))
                {
                    assignments.Add(new Assignment { Plant = p, Col = p.OldCol, Row = p.OldRow });
                }

                for (int water = 0; water <= 1; water++)
                {
                    bool wantWater = water == 1;
                    var pool = cells.Where(c => c.Water == wantWater).ToList();
                    var plants = inBedPlants.Where(p => p.Water == wantWater).ToList();
                    if (pool.Count == 0)
                    {
                        // 没有该类格子：不改动这类植物。
                        foreach (var p in plants) assignments.Add(new Assignment { Plant = p, Col = p.OldCol, Row = p.OldRow });
                        continue;
                    }
                    if (plants.Count == 0) continue;

                    var remaining = new List<Cell>(pool);
                    var p1 = plants.Where(p => p.Mature && p.NotFull).ToList();
                    var p2 = plants.Where(p => !p.Mature).ToList();
                    var p3 = plants.Where(p => p.Mature && !p.NotFull).ToList();

                    bool anyTier = remaining.Any(c => c.Tier > 0);
                    bool anyFert = remaining.Any(c => c.Fert);

                    // 1) 未成熟：先挑等级最低的肥料格，尽量把高等级肥料格留给成熟植物。
                    var p2Targets = new List<Cell>();
                    if (anyFert && p2.Count > 0)
                    {
                        var fertCells = remaining.Where(c => c.Fert)
                            .OrderBy(c => c.Tier).ThenBy(c => c.Y).ThenBy(c => c.X).ToList();
                        int n = Math.Min(p2.Count, fertCells.Count);
                        for (int i = 0; i < n; i++)
                        {
                            p2Targets.Add(fertCells[i]);
                            remaining.Remove(fertCells[i]);
                        }
                        for (int i = 0; i < p2Targets.Count; i++)
                        {
                            assignments.Add(new Assignment { Plant = p2[i], Col = p2Targets[i].X, Row = p2Targets[i].Y });
                        }
                        // 剩余没拿到肥料格的未成熟植物，如果还有等级差，稍后按高等级补；否则按“其余植物”保留原位。
                        p2 = p2.Skip(n).ToList();
                        if (p2.Count > 0) p3.AddRange(p2);
                    }
                    else
                    {
                        p3.AddRange(p2);
                    }

                    // 2) 成熟但耐久未满：只挑 tier>0 的格子，按等级从高到低。
                    if (anyTier && p1.Count > 0)
                    {
                        var highCells = remaining.Where(c => c.Tier > 0)
                            .OrderByDescending(c => c.Tier).ThenBy(c => c.Y).ThenBy(c => c.X).ToList();
                        int n = Math.Min(p1.Count, highCells.Count);
                        for (int i = 0; i < n; i++)
                        {
                            assignments.Add(new Assignment { Plant = p1[i], Col = highCells[i].X, Row = highCells[i].Y });
                            remaining.Remove(highCells[i]);
                        }
                        p1 = p1.Skip(n).ToList();
                        p3.AddRange(p1);
                    }
                    else
                    {
                        p3.AddRange(p1);
                    }

                    // 3) 其余植物：尽量保留自己的原位；原位被占的才去填剩余格。
                    var remainingSet = new HashSet<(int, int)>(remaining.Select(c => (c.X, c.Y)));
                    var remainingQueue = new Queue<Cell>(remaining.OrderBy(c => c.Y).ThenBy(c => c.X));
                    foreach (var p in p3)
                    {
                        if (remainingSet.Contains((p.OldCol, p.OldRow)))
                        {
                            assignments.Add(new Assignment { Plant = p, Col = p.OldCol, Row = p.OldRow });
                            remainingSet.Remove((p.OldCol, p.OldRow));
                        }
                        else
                        {
                            Cell c = default;
                            bool found = false;
                            while (remainingQueue.Count > 0)
                            {
                                var cand = remainingQueue.Dequeue();
                                if (remainingSet.Contains((cand.X, cand.Y)))
                                {
                                    c = cand;
                                    found = true;
                                    break;
                                }
                            }
                            if (!found)
                            {
                                // 容量不足（理论上 4 花圃 392 格远大于植物数），保留原位避免丢植物。
                                assignments.Add(new Assignment { Plant = p, Col = p.OldCol, Row = p.OldRow });
                            }
                            else
                            {
                                remainingSet.Remove((c.X, c.Y));
                                assignments.Add(new Assignment { Plant = p, Col = c.X, Row = c.Y });
                            }
                        }
                    }
                }

                if (assignments.Count != allPlants.Count)
                {
                    MelonLogger.Error($"[PvzRhMods] 整理花园：分配数量不一致（{assignments.Count}/{allPlants.Count}），取消");
                    return;
                }

                // 校验目标格不重复。重复说明算法有 bug，放弃。
                var targets = new HashSet<(int, int)>();
                foreach (var a in assignments)
                {
                    if (!targets.Add((a.Col, a.Row)))
                    {
                        MelonLogger.Error($"[PvzRhMods] 整理花园：目标格 {a.Col},{a.Row} 重复，取消");
                        return;
                    }
                }

                int moved = assignments.Count(a => a.Col != a.Plant.OldCol || a.Row != a.Plant.OldRow);
                int tierCount = cells.Count(c => c.Tier > 0);
                int fertCount = cells.Count(c => c.Fert);
                MelonLogger.Msg($"[PvzRhMods] 整理花园：格子 {cells.Count}（tier>0: {tierCount}, 肥料: {fertCount}），" +
                    $"成熟未满 {allPlants.Count(p => p.InBed && p.Mature && p.NotFull)}，未成熟 {allPlants.Count(p => p.InBed && !p.Mature)}，移动 {moved} 株");

                // 先保持原状快照；直接重建 Garden.plants，避免 MovePlantByGlove 把目标植物销毁。
                try
                {
                    garden.plants.Clear();
                    foreach (var a in assignments)
                    {
                        var p = a.Plant;
                        p.Plant.theColumn = a.Col;
                        p.Plant.theRow = a.Row;
                        p.Plant.data.theColumn = a.Col;
                        p.Plant.data.theRow = a.Row;
                        p.Plant.transform.position = BigGardenPlant.GetPosition(garden, a.Col, a.Row);
                        garden.plants.Add(Key(a.Col, a.Row), p.Plant);
                    }

                    if (garden.plants.Count != allPlants.Count)
                    {
                        throw new InvalidOperationException($"plant count changed after rebuild: {garden.plants.Count} != {allPlants.Count}");
                    }
                    foreach (var a in assignments)
                    {
                        var key = Key(a.Col, a.Row);
                        if (!garden.plants.ContainsKey(key) || garden.plants[key] != a.Plant.Plant)
                        {
                            throw new InvalidOperationException($"missing plant at {a.Col},{a.Row}");
                        }
                    }
                    if (garden.highLightPlant != null) garden.highLightPlant = null;
                    if (garden.plantOnMouse != null) garden.plantOnMouse = null;
                    if (moved > 0) SaveInfo.Instance?.SavePlayerData();
                }
                catch (Exception ex)
                {
                    // 回滚：用原坐标重建，绝不保存半完成状态。
                    try
                    {
                        garden.plants.Clear();
                        foreach (var p in allPlants)
                        {
                            p.Plant.theColumn = p.OldCol;
                            p.Plant.theRow = p.OldRow;
                            p.Plant.data.theColumn = p.OldCol;
                            p.Plant.data.theRow = p.OldRow;
                            p.Plant.transform.position = BigGardenPlant.GetPosition(garden, p.OldCol, p.OldRow);
                            garden.plants.Add(Key(p.OldCol, p.OldRow), p.Plant);
                        }
                    }
                    catch (Exception rollback)
                    {
                        MelonLogger.Error("[PvzRhMods] 整理花园回滚也失败: " + rollback);
                    }
                    MelonLogger.Error("[PvzRhMods] 整理花园失败，已尝试回滚: " + ex);
                }
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 整理花园失败: " + e);
            }
        }

        private static List<Cell> BuildCells(Garden garden, List<EquipmentData> equipment)
        {
            var cells = new List<Cell>();
            foreach (var bed in Beds)
            {
                for (int x = bed.minX; x <= bed.maxX; x++)
                {
                    for (int y = bed.minY; y <= bed.maxY; y++)
                    {
                        var key = Key(x, y);
                        if (garden.equipments.ContainsKey(key)) continue;
                        if (garden.freeBox != null && !garden.freeBox.HasTile(new Vector3Int(x, y, 0))) continue;

                        int mask = 0; // bit0 水壶, bit1 肥料, bit2 杀虫剂, bit3 唱片机
                        foreach (var e in equipment)
                        {
                            if (Math.Abs(x - e.theColumn) <= e.level && Math.Abs(y - e.theRow) <= e.level)
                            {
                                int bit = 1 << (int)e.theEquipmentType;
                                if (bit > 0 && bit <= 8) mask |= bit;
                            }
                        }
                        int tier = 0;
                        if ((mask & 1) != 0) tier++;
                        if ((mask & 4) != 0) tier++;
                        if ((mask & 8) != 0) tier++;
                        bool fert = (mask & 2) != 0;
                        bool water = garden.waterBox != null && garden.waterBox.HasTile(new Vector3Int(x, y, 0));
                        cells.Add(new Cell { X = x, Y = y, Tier = tier, Fert = fert, Water = water });
                    }
                }
            }
            return cells;
        }

        private static Il2CppSystem.ValueTuple<int, int> Key(int col, int row)
        {
            return new Il2CppSystem.ValueTuple<int, int>(col, row);
        }

        private static bool IsInBed(int col, int row)
        {
            foreach (var bed in Beds)
            {
                if (col >= bed.minX && col <= bed.maxX && row >= bed.minY && row <= bed.maxY) return true;
            }
            return false;
        }
    }
}
