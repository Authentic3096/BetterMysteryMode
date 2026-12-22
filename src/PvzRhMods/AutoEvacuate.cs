using System;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace PvzRhMods
{
    internal static class AutoEvacuate
    {
        // 与 TreasureManager.GetTask 里的等待时间一致。
        private const float NormalDuration = 10f;   // 常规撤离
        private const float ClosesDuration = 300f;  // 坚守撤离（5 分钟）

        private static int _lastId = int.MinValue;
        private static bool _triggered;
        private static bool _loggedOnce;

        public static void Tick(TreasureManager tm)
        {
            if (!Config.AutoEvacuateEnabled.Value) return;
            if (tm == null) return;
            if (GameAPP.theGameStatus != GameStatus.InGame) return;

            bool highDifficulty = TreasureData.difficulty >= TreasureDifficulty.Hell;
            float duration = highDifficulty ? ClosesDuration : NormalDuration;
            var taskType = highDifficulty
                ? TreasureTask.TaskType.ClosesEvacuate
                : TreasureTask.TaskType.NormalEvacuate;
            int margin = Math.Clamp(Config.Margin, 0, 600);
            float triggerAt = duration + margin;

            int id = tm.GetInstanceID();
            if (id != _lastId)
            {
                _lastId = id;
                _triggered = false;
                _loggedOnce = false;
                MelonLogger.Msg(
                    $"[PvzRhMods] 自动撤离已就绪：{(highDifficulty ? "坚守撤离（300 秒）" : "常规撤离（10 秒）")} + 冗余 {margin} 秒 → 剩余 {triggerAt:0} 秒时触发");
            }

            if (_triggered || tm.evacuated) return;

            var board = tm.board;
            if (board == null) return;
            var stats = board.boardStatistics;
            if (stats == null) return;

            float max = tm.maxTimer;
            if (max <= 0f) return;
            float remaining = max - stats.gameDuration;
            if (remaining <= 0f || remaining > triggerAt) return;

            // 已经有撤离任务在走（常规/丢包/任务/坚守），不再进入自动流程。
            if (tm.tasks != null && tm.tasks.Count > 0) return;

            // 不打断已经打开着的撤离菜单（玩家正在做选择）。
            if (UnityEngine.Object.FindObjectOfType<TreasureEvacuateMenu>() != null) return;

            if (!_loggedOnce)
            {
                _loggedOnce = true;
                MelonLogger.Msg(
                    $"[PvzRhMods] 自动撤离触发：剩余 {remaining:F1}s（{(highDifficulty ? "坚守" : "常规")} {duration:0}s + 冗余 {margin}s），调用 TreasureManager.GetTask({taskType})");
            }
            tm.GetTask(taskType);
            _triggered = true;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(TreasureManager), "Update")]
    internal static class TreasureManagerUpdatePatch
    {
        private static void Postfix(TreasureManager __instance)
        {
            try { AutoEvacuate.Tick(__instance); }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] AutoEvacuate tick failed: " + e);
            }
        }
    }
}
