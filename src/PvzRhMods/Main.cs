using System;
using HarmonyLib;
using MelonLoader;

[assembly: MelonInfo(typeof(PvzRhMods.Main), "PvzRhMods", "0.1.0", "Authentic3096")]
[assembly: MelonGame("LanPiaoPiao", "PlantsVsZombiesRH")]

namespace PvzRhMods
{
    public class Main : MelonMod
    {
        public override void OnInitializeMelon()
        {
            MelonLogger.Msg("[PvzRhMods] 初始化");
            try
            {
                Config.Init();
                new HarmonyLib.Harmony("PvzRhMods").PatchAll(typeof(Main).Assembly);
                MelonLogger.Msg("[PvzRhMods] Harmony 补丁已应用");
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 初始化失败: " + e);
            }
        }

        public override void OnUpdate()
        {
            try
            {
                if (SellPanel.IsOpen && UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Escape))
                {
                    SellPanel.Close();
                }
            }
            catch (Exception e)
            {
                MelonLogger.Error("[PvzRhMods] OnUpdate failed: " + e);
            }
        }
    }
}
