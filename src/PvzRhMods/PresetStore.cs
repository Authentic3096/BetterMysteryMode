using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace PvzRhMods
{
    internal sealed class PresetData
    {
        public int index { get; set; }
        public List<long> cardIds { get; set; } = new List<long>();
        public bool loadoutConfigured { get; set; }
        public List<int> advBuffs { get; set; } = new List<int>();
        public List<int> ultiBuffs { get; set; } = new List<int>();
        public List<int> ultiBuffsLv2 { get; set; } = new List<int>();
        public bool buffsConfigured { get; set; }
    }

    internal sealed class PresetFile
    {
        public int version { get; set; } = 1;
        public int selected { get; set; } = 1;
        public List<PresetData> presets { get; set; } = new List<PresetData>();
    }

    /// <summary>
    /// 6 套配装预设。预设只存 TreasureCardData.id（我们保证每张卡有唯一 id）；
    /// 词条预设只在玩家点“开始游戏”时从当前开局词条自动记住，避免再做一个词条编辑器。
    /// </summary>
    internal static class PresetStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
        };

        private static PresetFile _data;
        private static string _filePath;
        private static bool _fileExisted;
        private static bool _initializedFromCurrent;
        internal static bool IsApplying;

        public static bool BuffContext;
        private static bool SkipBuffCapture;

        private static string FilePath
        {
            get
            {
                if (_filePath == null)
                {
                    _filePath = Path.Combine(Application.persistentDataPath, "PvzRhMods", "presets.json");
                }
                return _filePath;
            }
        }

        public static void Load()
        {
            try
            {
                _filePath = Path.Combine(Application.persistentDataPath, "PvzRhMods", "presets.json");
                _fileExisted = File.Exists(_filePath);
                if (_fileExisted)
                {
                    var json = File.ReadAllText(_filePath, Encoding.UTF8);
                    _data = JsonSerializer.Deserialize<PresetFile>(json, JsonOptions);
                }
                if (_data == null) _data = new PresetFile();
                EnsureSix();
                ClampSelected();
                MelonLogger.Msg($"[PvzRhMods] 预设文件 {_filePath}，已加载 {_data.presets.Count} 套，当前预设 {_data.selected}");
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 读取预设文件失败（使用空预设）: " + e);
                _data = new PresetFile();
                EnsureSix();
            }
        }

        private static void EnsureSix()
        {
            if (_data.presets == null) _data.presets = new List<PresetData>();
            for (int i = 1; i <= 6; i++)
            {
                var p = _data.presets.FirstOrDefault(x => x != null && x.index == i);
                if (p == null)
                {
                    p = new PresetData { index = i };
                    _data.presets.Add(p);
                }
                if (p.cardIds == null) p.cardIds = new List<long>();
                if (p.advBuffs == null) p.advBuffs = new List<int>();
                if (p.ultiBuffs == null) p.ultiBuffs = new List<int>();
                if (p.ultiBuffsLv2 == null) p.ultiBuffsLv2 = new List<int>();
            }
            _data.presets = _data.presets.Where(x => x != null).OrderBy(x => x.index).ToList();
        }

        private static void ClampSelected()
        {
            if (_data.selected < 1 || _data.selected > 6) _data.selected = 1;
        }

        public static void Save()
        {
            try
            {
                EnsureSix();
                ClampSelected();
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var json = JsonSerializer.Serialize(_data, JsonOptions);
                File.WriteAllText(FilePath, json, new UTF8Encoding(false));
                _fileExisted = true;
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 保存预设文件失败: " + e);
            }
        }

        public static int Selected
        {
            get
            {
                if (_data == null) Load();
                ClampSelected();
                return _data.selected;
            }
        }

        public static void SetSelected(int index, bool save = true)
        {
            if (_data == null) Load();
            index = Math.Clamp(index, 1, 6);
            if (_data.selected == index) return;
            _data.selected = index;
            if (save) Save();
            MelonLogger.Msg($"[PvzRhMods] 当前出战预设 -> {index}");
        }

        public static PresetData Get(int index)
        {
            if (_data == null) Load();
            EnsureSix();
            index = Math.Clamp(index, 1, 6);
            return _data.presets.First(x => x.index == index);
        }

        /// <summary>
        /// 第一次使用 mod 时，把当前游戏的 equiped 状态收入预设1，避免一上来就把玩家的配装清空。
        /// </summary>
        public static void EnsureInitializedFromCurrent()
        {
            if (_data == null) Load();
            if (_initializedFromCurrent) return;
            _initializedFromCurrent = true;
            if (_fileExisted) return;
            EnsureCardIds(saveGame: true);
            var p = Get(1);
            p.cardIds = CurrentEquipedIds(14);
            p.loadoutConfigured = true;
            _data.selected = 1;
            Save();
            MelonLogger.Msg("[PvzRhMods] 首次使用：已把当前配装保存为预设 1");
        }

        public static void EnsureCardIds(bool saveGame = true)
        {
            var cards = TreasureData.treasureCards;
            if (cards == null) return;
            var used = new HashSet<long>();
            long max = 0;
            foreach (var c in cards)
            {
                if (c == null) continue;
                if (c.id > 0 && used.Add(c.id) && c.id > max) max = c.id;
            }
            bool changed = false;
            foreach (var c in cards)
            {
                if (c == null) continue;
                if (c.id > 0 && used.Contains(c.id)) continue;
                long next = max + 1;
                if (next <= 0) next = 1;
                max = next;
                c.id = next;
                used.Add(next);
                changed = true;
            }
            if (changed)
            {
                MelonLogger.Msg("[PvzRhMods] 已给缺少 id 的卡补唯一编号");
                if (saveGame) SaveInfo.Instance?.SavePlayerData();
            }
        }

        public static List<long> CurrentEquipedIds(int limit = 14)
        {
            var result = new List<long>();
            var cards = TreasureData.treasureCards;
            if (cards == null) return result;
            foreach (var c in cards)
            {
                if (c == null || !c.equiped) continue;
                if (c.id <= 0) continue;
                result.Add(c.id);
                if (result.Count >= limit) break;
            }
            return result;
        }

        public static void CaptureCurrentLoadout()
        {
            if (IsApplying) return;
            EnsureCardIds();
            var p = Get(Selected);
            var ids = CurrentEquipedIds(14);
            // 只有实际变化才写 sidecar，避免每次 UI 刷新都落盘。
            if (!ids.SequenceEqual(p.cardIds))
            {
                p.cardIds = ids;
                p.loadoutConfigured = true;
                Save();
            }
            else if (!p.loadoutConfigured)
            {
                p.loadoutConfigured = true;
                Save();
            }
            if (SaveInfo.Instance != null) SaveInfo.Instance.SavePlayerData();
        }

        public static void ApplyLoadout(int index)
        {
            EnsureCardIds();
            var p = Get(index);
            if (!p.loadoutConfigured)
            {
                // 新预设第一次被使用时，以当前配装为起点，避免误清空玩家现有配装。
                p.cardIds = CurrentEquipedIds(14);
                p.loadoutConfigured = true;
                Save();
            }
            IsApplying = true;
            try
            {
                var wanted = new HashSet<long>(p.cardIds ?? new List<long>());
                int count = 0;
                foreach (var c in TreasureData.treasureCards)
                {
                    if (c == null) continue;
                    bool on = count < 14 && wanted.Contains(c.id);
                    c.equiped = on;
                    if (on) count++;
                }
                if (SaveInfo.Instance != null) SaveInfo.Instance.SavePlayerData();
            }
            finally
            {
                IsApplying = false;
            }
        }

        public static void SignalMysterySeedScreen()
        {
            BuffContext = true;
            SkipBuffCapture = false;
            ApplyConfiguredBuffs();
        }

        private static void ApplyConfiguredBuffs()
        {
            try
            {
                var tm = TravelMgr.Instance;
                if (tm == null || tm.data == null) return;
                var p = Get(Selected);
                if (!p.buffsConfigured) return;

                var data = tm.data;
                var oldAdv = ReadInts(data.advBuffs);
                var oldUlti = ReadInts(data.ultiBuffs);
                var oldLv2 = ReadInts(data.ultiBuffs_lv2);

                WriteInts(data.advBuffs, p.advBuffs);
                WriteInts(data.ultiBuffs, p.ultiBuffs);
                WriteInts(data.ultiBuffs_lv2, p.ultiBuffsLv2);

                int cost = TreasureData.GetBuffCost();
                if (cost > TreasureData.treasureMoney)
                {
                    // 资产不足：不自动开，清空当前词条，让玩家在“查看词条”里自行选择。
                    WriteInts(data.advBuffs, null);
                    WriteInts(data.ultiBuffs, null);
                    WriteInts(data.ultiBuffs_lv2, null);
                    SkipBuffCapture = true;
                    MelonLogger.Msg($"[PvzRhMods] 预设 {p.index} 词条需要 {cost} 资产，当前只有 {TreasureData.treasureMoney}，本次不自动开启");
                }
                else
                {
                    SkipBuffCapture = false;
                    MelonLogger.Msg($"[PvzRhMods] 预设 {p.index} 已自动开词条，消耗 {cost} 资产（开局时由游戏扣除）");
                }
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 应用预设词条失败: " + e);
            }
        }

        public static void CaptureBuffsIfAffordable()
        {
            if (!BuffContext) return;
            try
            {
                var tm = TravelMgr.Instance;
                if (tm == null || tm.data == null) return;
                int cost = TreasureData.GetBuffCost();
                if (cost > TreasureData.treasureMoney)
                {
                    MelonLogger.Msg("[PvzRhMods] 当前词条资产不足，本次不更新预设词条");
                    return; // 保留 BuffContext，玩家调整后还能再开始
                }
                if (SkipBuffCapture && cost == 0)
                {
                    // 上一次因为资产不足被清空；玩家没有新选词条就直接开始，不要用空词条覆盖预设。
                    return;
                }
                var p = Get(Selected);
                var adv = ReadInts(tm.data.advBuffs);
                var ulti = ReadInts(tm.data.ultiBuffs);
                var lv2 = ReadInts(tm.data.ultiBuffs_lv2);
                bool changed = !adv.SequenceEqual(p.advBuffs) || !ulti.SequenceEqual(p.ultiBuffs) || !lv2.SequenceEqual(p.ultiBuffsLv2);
                p.advBuffs = adv;
                p.ultiBuffs = ulti;
                p.ultiBuffsLv2 = lv2;
                p.buffsConfigured = true;
                Save();
                BuffContext = false;
                SkipBuffCapture = false;
                if (changed) MelonLogger.Msg($"[PvzRhMods] 已把当前词条保存到预设 {p.index}");
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 保存预设词条失败: " + e);
            }
        }

        private static List<int> ReadInts<T>(Il2CppSystem.Collections.Generic.List<T> list) where T : struct, Enum
        {
            var result = new List<int>();
            if (list == null) return result;
            foreach (var v in list) result.Add(Convert.ToInt32(v));
            return result;
        }

        private static void WriteInts<T>(Il2CppSystem.Collections.Generic.List<T> list, List<int> values) where T : struct, Enum
        {
            if (list == null) return;
            list.Clear();
            if (values == null) return;
            foreach (var v in values) list.Add((T)Enum.ToObject(typeof(T), v));
        }
    }
}
