# PvzRhMods

《植物大战僵尸融合版 4.2》的 MelonLoader mod：修正高难度神秘模式的撤离选择，并加入“自动常规撤离 / 自动坚守撤离”。

> 非官方 mod。请自备游戏合法副本，不随 mod 分发任何游戏文件。

## 功能

### 1. 高难度撤离不再随机

神秘模式在 **炼狱 / 进化 / 命运**（`TreasureDifficulty >= Hell`）下，撤离菜单固定为：

- **任务撤离**（召唤僵王博士）
- **坚守撤离**（坚守 5 分钟后自动撤离）

不再刷新随机结果。低难度（简单 / 困难）保持原版的“常规撤离 / 丢包撤离”。

> 说明：原版高难度菜单只有两个选项槽（另一个是“取消”）：槽 1 固定是“丢包撤离”，槽 2 在“任务 / 坚守”里随机。为了不用重排石头窗口就把任务和坚守同时放进去，高难度下不再显示“丢包撤离”。想保留丢包的话需要另做三按钮布局（见“已知限制”）。

### 2. 自动撤离（默认开启，冗余时间默认 20 秒）

设置项名称：**自动常规撤离和坚守撤离**。

自动按难度选择同一种撤离方式：

| 神秘模式难度 | 自动使用的撤离 | 游戏内所需时间 |
| --- | --- | --- |
| 简单 / 困难 | 常规撤离（`NormalEvacuate`） | 10 秒 |
| 炼狱 / 进化 / 命运 | 坚守撤离（`ClosesEvacuate`） | 300 秒（5 分钟） |

**触发时机 = 撤离所需时间 + 冗余时间**：

- 常规：剩余时间 ≤ 10 + 冗余（默认 20）= **剩余 30 秒** 时触发；
- 坚守：剩余时间 ≤ 300 + 冗余（默认 20）= **剩余 5:20** 时触发。

触发时调用与玩家手动点击相同的入口：

```csharp
TreasureManager.Instance.GetTask(NormalEvacuate);   // 简单 / 困难
TreasureManager.Instance.GetTask(ClosesEvacuate);   // 炼狱 / 进化 / 命运
```

- 只读 `TreasureManager.maxTimer - board.boardStatistics.gameDuration` 判断剩余时间。
- 仅在 `GameAPP.theGameStatus == InGame`、未撤离、没有进行中的撤离任务、且撤离菜单没有打开时触发。
- 每局只触发一次；暂停/菜单期间不触发，恢复后若仍满足条件会补触发。
- **不改** 撤离等待计时、奖励、出怪或任何其他游戏逻辑；只自动发出“点击”。

### 3. 设置项写进游戏原生设置页

在首页「设置」页的开关列表末尾追加：

- `自动常规撤离和坚守撤离`：开关
- `冗余时间：20 秒`：当前值
- `- 5 秒` / `+ 5 秒`：步进（0～600 秒）

**数值设置只有“冗余时间”这一项**（默认 20 秒，切换步进 5 秒）。修改即时生效（每帧读开关/冗余时间，不需要重启）。配置保存在 `UserData/MelonPreferences.cfg`：

```ini
[PvzRhMods]
AutoEvacuateEnabled = true
AutoEvacuateMarginSeconds = 20
KeepSeedEnabled = true
KeepImitaterEnabled = true
```

### 4. 留种（设置项，默认开启）

对局中，配置带入的卡如果剩余耐久 ≤ 当前难度单次种植消耗（普通 1、困难 2、炼狱 3、进化 4；命运不扣耐久，不触发），会自动从种子栏退回战斗内背包。卡不会被删除，仍在本局结算名单里；不是只判断 `耐久 == 1`。

### 5. 保留模仿者（设置项，默认开启）

- 结算自动丢弃低价值卡牌时：`LevelEnd` 期间把 `Imitater` / `DiamondImitater` 的品质临时视为最高（高于红卡），优先回仓；
- 批量出售绿色（`FastSell("Green")`）时跳过模仿者；
- 手动单卖仍然允许。

### 6. 仓库批量出售

仓库菜单打开时，左上角会出现 **PvzRhMods 仓库** 面板：

- `一键卖出` → 展开六个品质勾选项（白/绿/蓝/紫/金/红）+ `卖出所选品质`；
- `卖出所有非红色植物` → 直接卖出所有非红卡（保留模仿者开启时跳过模仿者）。

面板用 IMGUI 绘制（不是游戏原生石头 UI），这是为了先保证功能可用；后续可以改成原生 UI。

### 7. 设置页分割线（进行中）

在原生设置页末尾插入占位 + 一条横跨两列的分割线，之后 mod 设置重新按两列排布（自动撤离 / 冗余时间 / 留种 / 保留模仿者 / -5 / +5）。

### 8. 大花园 RTS 视角（F8 切换，Tab 切花圃）

保留原有角色移动；在进入大花园后：

- 按 **F8**：进入 RTS 视角。镜头直接框住整个花圃（通过 `freeBox` 可种植格自动聚类找 4 个花圃），角色移动/相机跟随暂停。
- 按 **Tab**：在 RTS 视角下切换下一个花圃。
- 按 **F8**：退出 RTS 视角，恢复角色移动和相机跟随。
- RTS 视角下从背包拿起植物卡（`Garden.cardOnMouse != null`）时，背包 CanvasGroup 自动变为 0.15 半透明；放下植物后恢复为不透明。

> 这一版是按代码结构实现的，尚未实机验证 4 个花圃的相机取景/缩放效果；如果视角不合适，请告诉我实际看到的情况。

## 还没做（下一批）

- 配装页 **6 套自由编号预设** + 进入难度弹窗选择预设；
- 大花园新增 **14×6 自动照料种植区**；
- 每套预设的 **预设词条自动开启**。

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
- 便携 .NET 6：`<游戏根目录>\dotnet`
- MelonLoader 0.7.5、Il2CppInterop 生成的程序集在游戏目录

```powershell
.\scripts\build.ps1            # 构建并复制到 <游戏>\Mods
.\scripts\build.ps1 -NoDeploy  # 只构建
```

`PvzRhMods.csproj` 直接引用 .NET 6 运行时的实现程序集（本机没有 net6 targeting pack），目标框架仍是 `net6.0`。

## 验证记录

前一个版本（固定 5:20 阈值）里已实测过：

- 设置页注入（原生 `GridLayoutGroup` 克隆行）、开关/步进按钮能改值并写 `MelonPreferences.cfg`。
- 以炼狱难度打开撤离菜单，两个按钮标签同时为“任务撤离 / 坚守撤离”。
- 移除探针后的最终构建能正常加载。

**2026-12-22 这次改为“常规/坚守自动 + 冗余时间”后只做了编译和部署，没有做实机运行**（按用户要求由用户自行测试）。

## 已知限制

- 只测试过 4.2 的 UI 结构；游戏更新（4.3+）可能改变 IL2CPP 方法/字段或设置页结构，需要重新适配。
- 高难度“丢包撤离”被“任务/坚守”替代（原生仅两个选项槽）。要同时保留三个选项需要改菜单布局。
- 自动撤离不处理“任务撤离”和“丢包撤离”；只处理当前难度下可用的常规/坚守。
- 尚未向 PVZRH-Mod-MMC 的在线模组库提交；目前是本地 mod。

## 目录

- `src/PvzRhMods/` — mod 源码（`Main.cs`、`Config.cs`、`AutoEvacuate.cs`、`EvacPatch.cs`、`SettingsUi.cs`）
- `docs/decompile-notes.md` — 4.2 反编译定位记录（`TreasureManager` / `TreasureEvacuateMenu` / `OptionMenu`）
- `scripts/build.ps1` — 构建/部署脚本
- `tools/` — 开发期工具（Cpp2IL、MelonLoader 压缩包、MMC 源码），**不进入发布包**
- `dist/` — 发布包

## 会话链

- 2026-12-22 `2026-12-22-PVZ神秘模式撤离改动与模组管理`：方案讨论 → 反编译 → MelonLoader 安装 → 探针 → 实现与验证。反编译产物在该会话目录的 `cpp2il_out/`、`cpp2il_cs/`、`cpp2il_isil/`，日志与截图也在该目录。
