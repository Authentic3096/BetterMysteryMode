using MelonLoader;

namespace PvzRhMods
{
    internal static class Config
    {
        internal static MelonPreferences_Category Category;
        internal static MelonPreferences_Entry<bool> AutoEvacuateEnabled;
        internal static MelonPreferences_Entry<int> AutoEvacuateMarginSeconds;

        public static void Init()
        {
            Category = MelonPreferences.CreateCategory("PvzRhMods", "PvZ 融合版 Mod 设置");
            AutoEvacuateEnabled = Category.CreateEntry(
                "AutoEvacuateEnabled",
                true,
                "自动常规撤离和坚守撤离",
                "开启后：低难度（简单/困难）自动常规撤离；高难度（炼狱/进化/命运）自动坚守撤离。");
            AutoEvacuateMarginSeconds = Category.CreateEntry(
                "AutoEvacuateMarginSeconds",
                20,
                "冗余时间（秒）",
                "触发时机 = 撤离所需时间 + 冗余时间。常规撤离需 10 秒，坚守撤离需 300 秒，默认冗余 20 秒。");
        }

        public static int Margin => AutoEvacuateMarginSeconds.Value;
    }
}
