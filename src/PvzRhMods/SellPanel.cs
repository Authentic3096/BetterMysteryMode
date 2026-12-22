using System.Collections.Generic;
using System.Reflection;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace PvzRhMods
{
    internal static class SellPanel
    {
        private static readonly string[] QualityNames = { "白", "绿", "蓝", "紫", "金", "红" };
        private static readonly bool[] Selected = new bool[6];
        private static bool _open;
        private static Font _font;
        private static bool _fontTried;

        public static void Draw()
        {
            var menu = TreasureWarehouseMenu.Instance;
            if (menu == null || menu.gameObject == null || !menu.gameObject.activeInHierarchy) return;

            EnsureFont();
            if (_font != null) GUI.skin.font = _font;

            var rect = new Rect(30f, 60f, _open ? 300f : 270f, _open ? 330f : 110f);
            GUI.Box(rect, "PvzRhMods 仓库");
            GUILayout.BeginArea(new Rect(rect.x + 10f, rect.y + 30f, rect.width - 20f, rect.height - 40f));

            if (GUILayout.Button("一键卖出"))
            {
                _open = !_open;
            }
            if (GUILayout.Button("卖出所有非红色植物"))
            {
                SellHelper.SellAllNonRed(menu);
                Refresh(menu);
            }

            if (_open)
            {
                GUILayout.Space(6f);
                GUILayout.Label("勾选要出售的品质：");
                for (int i = 0; i < 6; i++)
                {
                    Selected[i] = GUILayout.Toggle(Selected[i], QualityNames[i]);
                }

                GUILayout.Space(4f);
                if (GUILayout.Button("卖出所选品质"))
                {
                    var levels = new List<CardLevel>();
                    for (int i = 0; i < 6; i++)
                    {
                        if (Selected[i]) levels.Add((CardLevel)i);
                    }
                    if (levels.Count == 0)
                    {
                        MelonLogger.Msg("[PvzRhMods] 请先勾选至少一个品质");
                    }
                    else
                    {
                        SellHelper.SellQualities(menu, levels, Config.KeepImitaterEnabled.Value);
                        Refresh(menu);
                    }
                }
                if (GUILayout.Button("关闭"))
                {
                    _open = false;
                }
            }

            GUILayout.EndArea();
        }

        private static void Refresh(TreasureWarehouseMenu menu)
        {
            try
            {
                var method = typeof(TreasureWarehouseMenu).GetMethod("InitCards",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                method?.Invoke(menu, null);
            }
            catch (System.Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 仓库刷新失败（重新打开仓库可刷新）: " + e);
            }
        }

        private static void EnsureFont()
        {
            if (_fontTried) return;
            _fontTried = true;
            try
            {
                _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 18);
            }
            catch (System.Exception e)
            {
                MelonLogger.Error("[PvzRhMods] 创建 IMGUI 字体失败: " + e);
            }
        }
    }
}
