using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace PvzRhMods
{
    /// <summary>
    /// 大花园 RTS 视角：F8 进入/退出；RTS 视角下 Tab 切换花圃。
    /// 保留原有角色移动模式：退出 RTS 后恢复相机跟随与角色控制。
    /// 不改 Garden.plants 数据，只移动相机、禁用角色输入；拿植物时让背包半透明。
    /// </summary>
    internal static class RtsView
    {
        private struct Bed
        {
            public Vector2 Center;
            public float Size;
        }

        public static bool Active;
        private static GardenCamera _camera;
        private static Transform _savedFollow;
        private static Vector3 _savedCameraPosition;
        private static float _savedSize;
        private static int _bedIndex;
        private static List<Bed> _beds;
        private static int _lastToggleFrame = -1;
        private static int _lastTabFrame = -1;
        private static int _lastOrganizeFrame = -1;

        public static void OnGardenUpdate(Garden garden)
        {
            if (garden == null || garden != Garden.Instance) return;

            if ((Input.GetKeyDown(KeyCode.F8) || Input.GetKeyDown(KeyCode.R)) && Time.frameCount != _lastToggleFrame)
            {
                _lastToggleFrame = Time.frameCount;
                Toggle(garden);
            }

            if (Active)
            {
                if (Input.GetKeyDown(KeyCode.Tab) && Time.frameCount != _lastTabFrame)
                {
                    _lastTabFrame = Time.frameCount;
                    Next();
                }
                if (Input.GetKeyDown(KeyCode.G) && Time.frameCount != _lastOrganizeFrame)
                {
                    _lastOrganizeFrame = Time.frameCount;
                    GardenOrganizer.Organize(garden);
                }
                UpdateBagTransparency(garden);
            }
        }

        public static void Toggle(Garden garden)
        {
            if (Active)
            {
                Exit();
            }
            else
            {
                Enter(garden);
            }
        }

        public static void Enter(Garden garden)
        {
            _camera = UnityEngine.Object.FindObjectOfType<GardenCamera>();
            if (_camera == null || _camera.theCamrea == null)
            {
                MelonLogger.Error("[PvzRhMods] 找不到 GardenCamera，RTS 视角无法开启");
                return;
            }

            _savedFollow = _camera.follow;
            _savedCameraPosition = _camera.theCamrea.transform.position;
            _savedSize = _camera.theCamrea.orthographicSize;

            if (_beds == null || _beds.Count == 0) _beds = FindBeds(garden);
            if (_beds == null || _beds.Count == 0)
            {
                MelonLogger.Error("[PvzRhMods] 没有找到可种植区（freeBox 无 Tile），RTS 视角无法开启");
                return;
            }

            _bedIndex = FindNearestBed(garden);
            _camera.follow = null;
            Active = true;
            ApplyCamera();
            MelonLogger.Msg($"[PvzRhMods] RTS 视角开启（{_beds.Count} 个花圃），Tab 切换花圃，F8 退出");
        }

        public static void Exit()
        {
            Active = false;
            RestoreBag();
            if (_camera != null)
            {
                _camera.follow = _savedFollow;
                if (_camera.theCamrea != null)
                {
                    _camera.theCamrea.orthographicSize = _savedSize;
                    _camera.theCamrea.transform.position = _savedCameraPosition;
                }
            }
            _camera = null;
            LogHotkeyState();
        }

        public static void ResetState()
        {
            Active = false;
            _camera = null;
            _savedFollow = null;
            _beds = null;
            _bedIndex = 0;
        }

        private static void Next()
        {
            if (_beds == null || _beds.Count == 0) return;
            _bedIndex = (_bedIndex + 1) % _beds.Count;
            ApplyCamera();
            MelonLogger.Msg($"[PvzRhMods] RTS 花圃 {_bedIndex + 1}/{_beds.Count}");
        }

        private static void ApplyCamera()
        {
            if (_camera == null || _camera.theCamrea == null || _beds == null || _beds.Count == 0) return;
            var bed = _beds[_bedIndex];
            _camera.theCamrea.transform.position = new Vector3(bed.Center.x, bed.Center.y, _savedCameraPosition.z);
            _camera.theCamrea.orthographicSize = bed.Size;
        }

        private static int FindNearestBed(Garden garden)
        {
            if (_beds == null || _beds.Count == 0) return 0;
            Vector2 pos = Vector2.zero;
            if (garden.player != null) pos = garden.player.transform.position;
            int best = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < _beds.Count; i++)
            {
                float d = (_beds[i].Center - pos).sqrMagnitude;
                if (d < bestSq)
                {
                    bestSq = d;
                    best = i;
                }
            }
            return best;
        }

        private static List<Bed> FindBeds(Garden garden)
        {
            var result = new List<Bed>();
            if (garden == null || garden.freeBox == null) return result;

            var freeBox = garden.freeBox;
            var bounds = freeBox.cellBounds;
            var cells = new HashSet<Vector2Int>();
            for (int x = bounds.xMin; x < bounds.xMax; x++)
            {
                for (int y = bounds.yMin; y < bounds.yMax; y++)
                {
                    if (freeBox.HasTile(new Vector3Int(x, y, 0))) cells.Add(new Vector2Int(x, y));
                }
            }

            var visited = new HashSet<Vector2Int>();
            var clusters = new List<List<Vector2Int>>();
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            foreach (var start in cells)
            {
                if (visited.Contains(start)) continue;
                var cluster = new List<Vector2Int>();
                var queue = new Queue<Vector2Int>();
                queue.Enqueue(start);
                visited.Add(start);
                while (queue.Count > 0)
                {
                    var c = queue.Dequeue();
                    cluster.Add(c);
                    foreach (var d in dirs)
                    {
                        var n = c + d;
                        if (!cells.Contains(n) || visited.Contains(n)) continue;
                        visited.Add(n);
                        queue.Enqueue(n);
                    }
                }
                if (cluster.Count >= 8) clusters.Add(cluster);
            }

            // freeBox 一共 5 块：中央 20×15 的大厅/水池 + 4 块 14×7 的花圃。
            // RTS 视角只框 4 个花圃；中央大厅不是花圃，不能用“取最大的 4 块”。
            var cellSize = garden.tilemap != null ? garden.tilemap.cellSize : Vector3.one;
            float pad = Mathf.Max(cellSize.x, cellSize.y) * 1.5f;
            float aspect = _camera != null && _camera.theCamrea != null ? Mathf.Max(0.1f, _camera.theCamrea.aspect) : 16f / 9f;

            foreach (var cluster in clusters)
            {
                int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
                foreach (var c in cluster)
                {
                    if (c.x < minX) minX = c.x;
                    if (c.x > maxX) maxX = c.x;
                    if (c.y < minY) minY = c.y;
                    if (c.y > maxY) maxY = c.y;
                }

                if (maxX - minX > 15 || maxY - minY > 8) continue;

                Vector3 a = freeBox.GetCellCenterWorld(new Vector3Int(minX, minY, 0));
                Vector3 b = freeBox.GetCellCenterWorld(new Vector3Int(maxX, maxY, 0));
                float halfW = Mathf.Abs(b.x - a.x) * 0.5f + pad;
                float halfH = Mathf.Abs(b.y - a.y) * 0.5f + pad;
                result.Add(new Bed
                {
                    Center = new Vector2((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f),
                    // 四边工具条会挡住最外圈植物，镜头再拉远一点。
                    Size = Mathf.Max(halfH, halfW / aspect) * 1.18f,
                });
            }

            result.Sort((a, b) =>
            {
                int cmp = b.Center.y.CompareTo(a.Center.y);
                return cmp != 0 ? cmp : a.Center.x.CompareTo(b.Center.x);
            });
            return result;
        }

        private static void UpdateBagTransparency(Garden garden)
        {
            var bag = UnityEngine.Object.FindObjectOfType<GardenBagMenu>();
            if (bag == null || bag.canvasGroup == null) return;
            bag.canvasGroup.alpha = garden.cardOnMouse != null ? 0.15f : 1f;
        }

        private static void RestoreBag()
        {
            var bag = UnityEngine.Object.FindObjectOfType<GardenBagMenu>();
            if (bag != null && bag.canvasGroup != null) bag.canvasGroup.alpha = 1f;
        }

        private static void LogHotkeyState()
        {
            MelonLogger.Msg("[PvzRhMods] RTS 视角关闭，恢复角色移动与相机跟随");
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Garden), "Update")]
    internal static class GardenUpdateRtsPatch
    {
        private static void Postfix(Garden __instance)
        {
            try { RtsView.OnGardenUpdate(__instance); }
            catch (System.Exception e) { MelonLogger.Error("[PvzRhMods] RTS update failed: " + e); }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Garden), "Awake")]
    internal static class GardenAwakeRtsPatch
    {
        private static void Prefix()
        {
            try { RtsView.ResetState(); }
            catch (System.Exception e) { MelonLogger.Error("[PvzRhMods] RTS reset failed: " + e); }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(GardenPlayer), "Update")]
    internal static class GardenPlayerUpdateRtsPatch
    {
        private static bool Prefix()
        {
            return !RtsView.Active;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(GardenPlayer), "FixedUpdate")]
    internal static class GardenPlayerFixedUpdateRtsPatch
    {
        private static bool Prefix()
        {
            return !RtsView.Active;
        }
    }
}
