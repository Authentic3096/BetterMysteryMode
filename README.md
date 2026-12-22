# PvzRhMods

《植物大战僵尸融合版 4.2》的 MelonLoader mod：修正高难度神秘模式的撤离选择，并加入可选的“自动坚守”。

> 非官方 mod。请自备游戏合法副本，不随 mod 分发任何游戏文件。

## 功能

### 1. 高难度撤离不再随机

神秘模式在 **炼狱 / 进化 / 命运**（`TreasureDifficulty >= Hell`）下，撤离菜单固定为：

- **任务撤离**（召唤僵王博士）
- **坚守撤离**（坚守 5 分钟后自动撤离）

不再刷新随机结果。低难度（简单 / 困难）保持原版的“常规撤离 / 丢包撤离”。

> 说明：原版高难度菜单只有两个选项槽（另一个是“取消”）：槽 1 固定是“丢包撤离”，槽 2 在“任务 / 坚守”里随机。为了不用重排石头窗口就把任务和坚守同时放进去，高难度下不再显示“丢包撤离”。想保留丢包的话需要另做三按钮布局（见“已知限制”）。

### 2. 自动坚守（默认开启，阈值默认 5:20）

当剩余行动时间到达阈值（默认 **320 秒 = 5:20**）时，自动调用与玩家点击“坚守撤离”完全相同的入口：

```csharp
TreasureManager.Instance.GetTask(TreasureTask.TaskType.ClosesEvacuate);
```

- 只读 `TreasureManager.maxTimer - board.boardStatistics.gameDuration` 判断剩余时间。
- 仅在高难度、`GameAPP.theGameStatus == InGame`、未撤离、没有进行中的撤离任务、且撤离菜单没有打开时触发。
- 每局只触发一次；暂停/菜单期间不触发，恢复后若仍满足条件会补触发。
- **不改** 5 分钟坚守计时、奖励、出怪或任何其他游戏逻辑。

### 3. 设置项写进游戏原生设置页

在首页「设置」页的开关列表末尾追加（与原生开关共用同一个 `GridLayoutGroup`）：

- `自动坚守（剩余时间到阈值时自动撤离）`：开关
- `自动坚守阈值：5:20`：当前值
- `- 5 秒` / `+ 5 秒`：步进按钮

修改即时生效（每帧读开关/阈值，不需要重启）。配置保存在 `UserData/MelonPreferences.cfg`：

```ini
[PvzRhMods]
AutoHoldEnabled = true
AutoHoldThresholdSeconds = 320
```

## 安装

1. 游戏目录安装 **MelonLoader 0.7.5**（IL2CPP / Unity 2022.3.62f1c1）。Windows 下 MelonLoader 需要 **.NET 6 运行时**。
   - 不想装系统级 .NET 6 的话，可以把便携版 .NET 6 运行时直接解压到 **`<游戏根目录>\dotnet`**；MelonLoader 会优先扫描这个目录（实测无需设置 `DOTNET_ROOT`，MMC 直接启动也生效）。
2. 把 `PvzRhMods.dll` 放进 **`<游戏根目录>\Mods`**。
   - 注意：MelonLoader 实际读取的是游戏根目录的 `Mods`，不是 `MelonLoader\Mods`。
   - PVZRH-Mod-MMC 的源码里 `getPluginsDirectory()` 在检测到 MelonLoader 时同样返回 `<gamePath>\Mods`，可直接管理本 mod（启用/禁用 = `.dll` ↔ `.dll-close`）。
3. 首次启动后 MelonLoader 会生成 `MelonLoader\Il2CppAssemblies`。

## 构建（开发者）

本机环境：

- 游戏：`C:\pvz_RH\植物大战僵尸融合版4.2\植物大战僵尸融合版4.2`
- .NET SDK 8：`%LOCALAPPDATA%\Microsoft\dotnet-sdk8\dotnet.exe`
- .NET 6 运行时（便携）：`C:\Users\Authentic3096\.dotnet6`
- MelonLoader 0.7.5、Il2CppInterop 生成的程序集在游戏目录

```powershell
.\scripts\build.ps1            # 构建并复制到 <游戏>\Mods
.\scripts\build.ps1 -NoDeploy  # 只构建
```

`PvzRhMods.csproj` 直接引用 .NET 6 运行时的实现程序集（本机没有 net6 targeting pack），目标框架仍是 `net6.0`。

## 已做的验证

- **设置页注入**：探针确认 `OptionMenu` 结构为 `ToggleView/Viewport/Content`（`GridLayoutGroup`，cell 700x100，2 列），克隆行可正常排入。
- **点击链路**：实际点击 `-5 秒` 使阈值 320→315、点击 `+5 秒` 变回 320；日志与 `MelonPreferences.cfg` 一致。点击“自动坚守”标签可切换为 `false` 并持久化。
- **撤离菜单**：以炼狱难度打开撤离菜单，两个按钮标签同时为“任务撤离 / 坚守撤离”，`taskType1/2` 被补丁覆盖（原版为“丢包 + 随机任务/坚守”）。
- **最终构建**：移除开发探针后启动游戏，MelonLoader 正常加载 mod，无异常日志。

尚未完成、需要你实操的验收：**进一局神秘模式（炼狱/进化/命运），布好阵，等到剩余 5:20 看是否自动开始坚守**。日志会打印：

```
[PvzRhMods] 高难度神秘模式已就绪：自动坚守=开，阈值=320s（5:20）
[PvzRhMods] 自动坚守触发：剩余 320.0s（阈值 320s），调用 TreasureManager.GetTask(ClosesEvacuate)
```

## 已知限制

- 只测试了 4.2；游戏更新（4.3+）可能改变 IL2CPP 方法/字段，需要重新适配。
- 高难度“丢包撤离”被“任务/坚守”替代（原生仅两个选项槽）。要同时保留三个选项需要改菜单布局（缩小/换行按钮或加高石头窗口）。
- 设置页的阈值行/按钮是运行时克隆并挂透明 Image 实现点击，不是原生按钮；游戏更新改设置页结构时可能需要调整。
- 尚未向 PVZRH-Mod-MMC 的在线模组库提交；目前是本地 mod。

## 目录

- `src/PvzRhMods/` — mod 源码（`Main.cs`、`Config.cs`、`AutoHold.cs`、`EvacPatch.cs`、`SettingsUi.cs`）
- `docs/decompile-notes.md` — 4.2 反编译定位记录（`TreasureManager` / `TreasureEvacuateMenu` / `OptionMenu`）
- `docs/images/` — 开发期截图
- `scripts/build.ps1` — 构建/部署脚本
- `tools/` — 开发期工具（Cpp2IL、MelonLoader 压缩包、MMC 源码），**不进入发布包**
- `dist/` — 发布包

## 会话链

- 2026-12-22 `2026-12-22-PVZ神秘模式撤离改动与模组管理`：方案讨论 → 反编译 → MelonLoader 安装 → 探针 → 实现与验证。反编译产物在该会话目录的 `cpp2il_out/`、`cpp2il_cs/`、`cpp2il_isil/`，日志与截图也在该目录。
