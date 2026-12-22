# PvZ 融合版 4.2 反编译笔记（神秘模式 / 设置页）

工具与版本（2026-12-22 实测）：
- 游戏：`C:\pvz_RH\植物大战僵尸融合版4.2\植物大战僵尸融合版4.2`，Unity 2022.3.62f1c1，IL2CPP metadata 31.1。
- `Il2CppDumper 6.7.46` **失败**（CodeRegistration 0），不要再用。
- `Cpp2IL 2022.1.0-pre-release.21` 成功（codereg 0x182C855F0, metareg 0x183193240）。
- 本会话产物：`C:\DSHwork\sessions\2026-12-22-PVZ神秘模式撤离改动与模组管理\cpp2il_out|cs|isil`
- 本机 .NET SDK 8：`%LOCALAPPDATA%\Microsoft\dotnet-sdk8\dotnet.exe`（PATH 里的 dotnet 只有运行时，无 SDK）。

## 神秘模式撤离

`TreasureManager`（`TreasureManager.cs`）字段：`maxTimer`(0x28)、`evacuated`(0x2D)、`taskType`(0x40)、`tasks`(Queue<TreasureTask>)、`board`。

- `Awake()` 按 `TreasureData.difficulty` 设 `maxTimer`：
  Normal(0)=600s，Hard(1)=900s，Hell(2)=1200s，Upgrade(3)=1500s，Fate(4)=1500s。
- `Update()`：当 `board.boardStatistics.gameDuration > maxTimer && !evacuated` → `UIMgr.EnterLoseMenu("撤离超时")`。
  因此“剩余时间” = `maxTimer - board.boardStatistics.gameDuration`。
- `Evacuate()`（点“撤离”按钮）：先按难度取一个等待秒数，若 `board` 的某项（0x88 字段的 +0x48）还没就绪，就提示 `汽车在{0:F0}秒后修理完毕`；否则 `UIResourcesLoader.Push(UIType 51)` 打开 `TreasureEvacuateMenu`，把 `manager` 传进去。
- `GetTask(TaskType)`：**这就是四种撤离的真正入口**。设 `evacuated` 防重入；生成 `TreasureTask`，设置等待时间：Normal=10s、LoseBag=30s、Closes(坚守)=300s、Mission=召唤僵王（无等待）；显示提示文本（坚守：“汽车将在5分钟后启动，请耐心等待！”）；入队；写 `taskType`。点击按钮即调用它，所以自动坚守调用 `GetTask(2)` 等价于玩家点击，不改其他逻辑。
- `TaskType`（嵌套在 `TreasureTask`）：`NormalEvacuate=0`、`LoseBagEvacuate=1`、`ClosesEvacuate=2`（坚守）、`MissionEvacuate=3`。

`TreasureEvacuateMenu`（弹出菜单，`UIResourcesLoader.Push(51)`）字段：
`manager`、`eva1Text`(List<TextMeshProUGUI>)、`taskType1`、`eva2Text`、`taskType2`。
两个按钮 `Evacuate1()` / `Evacuate2()` → `manager.GetTask(taskType1/2)` 后关闭菜单。

- `Start()` 决定两个按钮：
  - `difficulty <= 1`：按钮1=`常规撤离`(0)，按钮2=`丢包撤离`(1)。
  - `difficulty 2..4`：**按钮1=`丢包撤离`(1) 固定**；按钮2 由 `UnityEngine.Random.Range(0,2)` 随机为 `任务撤离`(3) 或 `坚守撤离`(2)。
- 结论：高难度实际是“丢包 + (任务|坚守 随机)”。用户说的“任务/坚守随机二选一”是按钮2。真正做到“任务与坚守同时存在”需决定是否保留丢包（见 README 的 Q16）。

## 首页设置菜单

`OptionMenu : BaseMenu`（`OptionMenu.cs`）17 个 `Toggle` 字段，全部映射到 `GameAPP.config`（`GameConfig`）的 bool 字段：`strongUltiZombieInRandom`、`leaderInRandom`、`levelZombieInRandom`、`enableBossHealthSlider`、`autoEnterGame`、`easyTravel`、`realEndless`、`disableBoardStatistics`、`shootingWithoutGlove`、`disablelevelTutor`、`wheatColor`、`disablePreSelectInAdv`、`distablexplodeFlash`、`disableSolarStarEffect`、`disableHealthToData`、`showBulletDamage`、`disableScreenShake`、`damagePop`（共 17 个，`OptionMenu` 字段偏移 0x40..0xC8）。

- `Start()`：把 `GameAPP.config` 的每个字段填进对应 Toggle（`set_isOn(value, sendCallback=false)` 语义）。
- `Update()`：**每帧**把每个 `Toggle.isOn` 写回 `GameAPP.config` 对应字段（+0x2C..+0x40）。所以原生设置就是“每帧热生效”，没有 Apply 按钮。
- 打开入口：`UIMgr.EnterOptionMenu()` → `UIResourcesLoader.Push(UIType 4)`。首页设置按钮通过 UnityEvent 调到它（代码里搜不到直接调用）。
- 面板里**只有 Toggle**，没有 Slider / InputField / 数字行。阈值控件需要自己造（计划：克隆一行 Toggle 作为行容器 + 造 −/+ 按钮）。

## 运行时 UI 实测（2026-12-22 探针）

`OptionMenu`：
- `OptionMenu(Clone)/ToggleView/Viewport/Content`：`GridLayoutGroup`，cell=(700,100)，spacing=(0,-10)，FixedColumnCount=2；`ContentSizeFitter` vertical=PreferredSize。
- 每行：`Background`（含 `Checkmark`）+ `Label`（`TMP_Text`，raycastTarget=true，pos=(100,8)，size=(600,80)）。
- 面板里没有任何 `UnityEngine.UI.Button`；底部功能按钮（`Goback`、`Buttons/F` 等）都是自定义 `UIButton`（`UnityEngine.UI.Image` + `BoxCollider2D` + `UIButton`，`clickEvent` 是 `UnityEvent`）。
- `AddComponent<Button>()` 返回 `null`（实测），所以阈值步进用**克隆行 + 透明 Image + 复用行上的 Toggle.onValueChanged**。
- 点击验证：`-5/+5` 能改阈值并写 `MelonPreferences.cfg`；点击“自动坚守”标签能切换开关。

`TreasureEvacuateMenu`（`Push(UIType 51)`）：
- `window`（320x257）下有 `text`/`text1`（“选择你的撤离方式”）、`EvacuateOption1`、`EvacuateOption2`、`Cancel`。
- 三个按钮均为 `Image + BoxCollider2D + UIButton`，size=(124,52)，pos=(−151.4,−97.8)/(−10.4,−97.8)/(129.2,−97.8)。
- 每个 `EvacuateOption` 下有两个 `TextMeshProUGUI`（`text (1)`、`text (1)_1`）；Start 会遍历 `eva1Text`/`eva2Text` 把两份都改成一样。
- **只有两个选项槽**（加一个 Cancel）；因此高难度保留“丢包 + 任务 + 坚守”三个选项需要重新排布窗口（窗口宽 320，三按钮已占 404 宽），本 mod 选择 B：固定为 `任务撤离 / 坚守撤离`，高难度不再显示丢包。

## 本机工具

- Cpp2IL：`C:\DSHwork\project\pvz-rh-mods\tools\cpp2il\Cpp2IL.exe`
- Il2CppDumper（失败品，仅留档）：`...\tools\il2cppdumper\`
- MelonLoader 0.7.5（下载中）：`...\tools\melonloader\MelonLoader.x64.zip`，`DotNetTarget=net6`，mod 目标 `net6.0`。
