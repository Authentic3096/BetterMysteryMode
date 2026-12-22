using System;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace PvzRhMods
{
    internal static class AutoHold
    {
        private static int _lastId = int.MinValue;
        private static bool _triggered;
        private static bool _loggedOnce;

        public static void Tick(TreasureManager tm)
        {
            if (!Config.AutoHoldEnabled.Value) return;
            if (tm == null) return;
            if (GameAPP.theGameStatus != GameStatus.InGame) return;
            if (TreasureData.difficulty < TreasureDifficulty.Hell) return;

            int id = tm.GetInstanceID();
            if (id != _lastId)
            {
                _lastId = id;
                _triggered = false;
                _loggedOnce = false;
                MelonLogger.Msg($"[PvzRhMods] 高难度神秘模式已就绪：自动坚守={(Config.AutoHoldEnabled.Value ? "开" : "关")}，阈值={Config.Threshold}s（{Config.Threshold / 60}:{Config.Threshold % 60:00}）");
            }

            if (_triggered || tm.evacuated) return;

            var board = tm.board;
            if (board == null) return;
            var stats = board.boardStatistics;
            if (stats == null) return;

            float max = tm.maxTimer;
            if (max <= 0f) return;
            float remaining = max - stats.gameDuration;
            int threshold = Config.Threshold;
            if (remaining <= 0f || remaining > threshold) return;

            if (tm.tasks != null && tm.tasks.Count > 0) return;

            // 不打断已经打开着的撤离菜单（玩家正在做选择）。
            if (UnityEngine.Object.FindObjectOfType<TreasureEvacuateMenu>() != null) return;

            if (!_loggedOnce)
            {
                _loggedOnce = true;
                MelonLogger.Msg($"[PvzRhMods] 自动坚守触发：剩余 {remaining:F1}s（阈值 {threshold}s），调用 TreasureManager.GetTask(ClosesEvacuate)");
            }
            tm.GetTask(TreasureTask.TaskType.ClosesEvacuate);
            _triggered = true;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(TreasureManager), "Update")]
    internal static class TreasureManagerUpdatePatch
    {
        private static void Postfix(TreasureManager __instance)
        {
            try { AutoHold.Tick(__instance); }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] AutoHold tick failed: " + e);
            }
        }
    }
}
