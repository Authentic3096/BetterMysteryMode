using MelonLoader;

namespace PvzRhMods
{
    internal static class Config
    {
        internal static MelonPreferences_Category Category;
        internal static MelonPreferences_Entry<bool> AutoHoldEnabled;
        internal static MelonPreferences_Entry<int> AutoHoldThresholdSeconds;

        public static void Init()
        {
            Category = MelonPreferences.CreateCategory("PvzRhMods", "PvZ 融合版 Mod 设置");
            AutoHoldEnabled = Category.CreateEntry(
                "AutoHoldEnabled",
                true,
                "自动坚守",
                "开启后：神秘模式炼狱/进化/命运，剩余时间到达阈值时自动开始坚守撤离。");
            AutoHoldThresholdSeconds = Category.CreateEntry(
                "AutoHoldThresholdSeconds",
                320,
                "自动坚守阈值（秒）",
                "剩余行动时间小于等于该值时自动开始坚守撤离。默认 320 秒 = 5:20。");
        }

        public static int Threshold => AutoHoldThresholdSeconds.Value;
    }
}
