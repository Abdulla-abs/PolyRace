# PolyRace：顽皮狮虚拟手柄与传感器示例

[English / 原始项目说明](README.md)

本仓库基于 [vthem/PolyRace](https://github.com/vthem/PolyRace)，演示 Unity 游戏如何接入顽皮狮虚拟手柄和手机传感器。手机触摸摇杆负责菜单导航，手机倾斜负责赛车转向，按钮负责加速、冲刺和刹车。

示例面向顽皮狮 Android TV 游戏宿主。游戏从宿主读取手机输入，手机连接、座位分配和传感器采集调度由宿主与手机端处理。仓库包含游戏和 Unity 端接入代码；运行完整示例还需要配套的 TV 宿主与手机应用。

## 环境与运行

| 项目 | 当前配置 |
| --- | --- |
| Unity 编辑器 | 2019.4.41f2 |
| 模型导入 | Blender 3.0，需可供 Unity 导入 `.blend` 文件 |
| 游戏场景 | `Assets/Scenes/Main_Scene.unity` |
| Android 导出 | IL2CPP、ARMv7、最低 API 19、目标 API 30 |
| Unity Input System | 1.2.0，沿用新输入系统 |
| 手机座位 | 单人，只读取物理手机座位 1 |

克隆包含示例的分支：

```sh
git clone --branch feature/polyrace-virtualpad-motion-20261208 https://github.com/Abdulla-abs/PolyRace.git
```

用 Unity 2019.4.41f2 打开项目，等待资源导入，打开主场景后运行。编辑器中可使用原有键盘和实体手柄输入。手机输入桥接只在 Android 真机运行时启用，编辑器不会连接 TV 或自动生成手机传感器读数。

`Packages/` 已内嵌本示例使用的依赖，包括 MeshFragmentation、Input System、TextMeshPro 和 Post Processing。原始 README 中的 Unity 2020.3.25f1 是上游配置；本分支使用上表中的 Unity 2019 版本。

## 接入的 SDK 与宿主接口

本示例使用 WPSky Pose SDK（顽皮狮姿态 SDK）中的独立虚拟手柄 motion 能力。来源包名为 `com.wpsky.pose`，源码预览版本为 `0.7.0-preview.2`。当前接入包含自动采集请求接口，不依赖相机登记、人物绑定或 `GameInputSession`。

仓库以源码快照方式引入以下文件，命名空间为 `Wpsky.Pose`：

- [VirtualPadMotion.cs](Assets/Scripts/Game/Input/WpskyMotion/VirtualPadMotion.cs)：采集请求、按帧读取、数据校验和转向映射。
- [AndroidVirtualPadMotionTransport.cs](Assets/Scripts/Game/Input/WpskyMotion/Internal/AndroidVirtualPadMotionTransport.cs)：通过 Unity 的 Android Java 接口访问宿主。

这两个文件随游戏程序集编译。`Packages/manifest.json` 没有安装完整的 `com.wpsky.pose` 包。本仓库中的快照不代表完整 SDK 已正式发布；升级时应核对配套宿主接口，并避免同时引入同名 SDK 类型。

| 通道 | Android 宿主类 | 本示例使用的接口 |
| --- | --- | --- |
| 虚拟手柄按键与摇杆 | `com.wpsky.android.game.runtime.RemoteInputSnapshot` | `isPlayerConnected`、`getSequence`、`getUdpKeyStatus`、`getUdpHatStatus` |
| 独立手机倾角 | `com.wpsky.android.game.runtime.RemoteMotionSnapshot` | `isSupported`、`setMotionRequested`、`readFrame` |

TV 宿主需要同时提供以上能力，手机端需要支持对应的虚拟手柄和传感器采集协议。游戏直接读取宿主快照，不在 Unity 内建立手机网络连接，也不直接读取电视设备的 `Input.gyro`。

只支持按键快照的旧宿主可继续提供菜单和按键输入。缺少 motion 类或采集请求接口时，游戏无法获得本示例所需的有效倾角。读取无效数据时，赛车转向归零。

## 操控规则

| 场景 | 手机操作 | 游戏行为 |
| --- | --- | --- |
| 菜单 | 触摸摇杆 | 在原有菜单按钮间移动焦点 |
| 菜单 | A / B | 确认 / 返回，沿用原有菜单绑定 |
| 比赛 | 左右倾斜手机 | 控制赛车左右转向 |
| 比赛 | 按住 A | 加速，同时触发原游戏的冲刺输入 |
| 比赛 | 松开 A | 油门归零，不再自动加速；赛车仍按原物理规则滑行 |
| 比赛 | 按住 B | 刹车；A、B 同按时，沿用原游戏冲刺优先于刹车的规则 |
| 原有开始与暂停流程 | 菜单键 Select / 开始键 Start | 映射为游戏的 Start 输入 |

Power 键由宿主处理，示例不将它映射为游戏操作。示例不依赖 X、Y 按钮。座位 2 的输入不参与本单人游戏。

### 菜单与赛车分开读取

[TvVirtualPadInput](Assets/Scripts/Game/Input/TvVirtualPadInput.cs) 由现有 [InputManager](Assets/Scripts/Game/Input/InputManager.cs) 在运行时挂载。

菜单使用 Unity Input System 中名为 `PolyRaceVirtualPad` 的 Gamepad。手机 A、B 分别映射到 South、East，Select（bit 10）和 Start（bit 11）都映射到 Start。触摸摇杆的 hat 映射到左摇杆，避开原游戏用 D-pad 切换镜头的绑定。

适配器只在按键或摇杆状态变化时发布菜单事件。空闲刷新不会重复确认或抢走鼠标焦点。读取宿主按键前后会核对序列号；读取中发生变化时，跳过这次更新，避免拼接不同快照。

赛车的 `Steer`、`Accelerate`、`Boost` 和 `Brake` 由适配器单独提供。倾角只写入赛车转向，不写入菜单 Gamepad。比赛中，触摸摇杆不控制赛车转向，倾斜手机也不会移动菜单焦点。

### 倾角映射

当前赛车调用如下：

```csharp
float steering = VirtualPadMotion.MapSteering(frame, 2f, 60f, 1f);
```

转向值范围为 `[-1, 1]`。死区为 2°，满量程为左右各 60°，指数为 1。死区外按角度线性映射：

| 相对倾角 | 转向值 |
| --- | --- |
| -60° 及更小的有效倾角 | -1，向左 |
| -31° | -0.5 |
| -2° 至 2° | 0 |
| 31° | 0.5 |
| 60° 及更大的有效倾角 | 1，向右 |

宿主提供相对倾角和有效性；游戏不自行计算手机定中。`MotionFrame` 包含座位、有效标记、相对倾角和序列号。`SetMotionRequested` 返回受理结果，受理成功后仍需检查 `TryRead` 是否取得有效帧。

### 采集请求与生命周期

Android 前台运行时，适配器在 Input System 的 Dynamic 更新阶段轮询。每隔约 2 秒检查 motion 能力；宿主支持后，为座位 1 调用 `SetMotionRequested(1, true)`。请求未获受理时，按该节奏重试。已受理后，不因普通读取或手机连接变化反复发送请求。

组件停用或游戏切入后台时，适配器撤销已受理的采集请求，并清空按键、摇杆和转向。返回前台后重新提出请求。组件停用时还会移除创建的 Gamepad。

手机首次连接后，`OwnsRacerInput` 在当前适配器生命周期内保持为真。[FlowManager](Assets/Scripts/Game/FlowManager.cs) 据此关闭该赛车的自动油门。断连时输入归零，也不会恢复自动油门；重连后继续读取当前宿主快照。首次使用虚拟手柄前，保留原有键盘、实体手柄及自动加速配置。

手机已连接、motion 不支持或帧无效时，转向为 0，按键仍可使用。宿主按键桥接异常时清空输入，并间隔约 2 秒尝试重连。传感器断流判定和过期输入清理依赖宿主，游戏消费宿主给出的有效性结果。

## 导出到顽皮狮 TV

先安装 Unity 2019.4.41f2 的 Android 构建支持及配套工具链。以下 PowerShell 命令从仓库根目录执行，编辑器路径按本机安装位置修改。输出目录位于仓库旁边，构建产物无需提交。

```powershell
$unityEditor = 'F:/unity_editer/2019.4.41f2/Editor/Unity.exe'
$projectPath = (Get-Location).Path
$exportRoot = [System.IO.Path]::GetFullPath((Join-Path $projectPath '../PolyRace-tv-export'))
New-Item -ItemType Directory -Path $exportRoot -Force | Out-Null
$env:POLYRACE_EXPORT_PATH = Join-Path $exportRoot 'android-export'
& $unityEditor -batchmode -nographics -quit -buildTarget Android `
    -projectPath $projectPath -executeMethod TvExport.Build `
    -logFile (Join-Path $exportRoot 'android-export.log')
```

[TvExport.Build](Assets/Editor/TvExport.cs) 会检查编辑器版本、新输入系统配置、模型网格、构建场景及缺失脚本，然后导出 Android 工程。检查 `android-export.log` 和 `build-result.txt`，确认结果为 `Succeeded`。

将导出的 `android-export/unityLibrary` 目录通过配套 TV 宿主的开发者导入功能导入，再在宿主中运行游戏。手机先连接到配套 TV，输入按宿主分配的物理座位送入游戏。本仓库不提供 TV 宿主或手机应用安装包。

## 验证与日志

在 Unity Test Runner 的 EditMode 中运行 `VirtualPadTests`，可检查菜单输入映射、菜单与倾角隔离、转向映射、原有 UI 导航和按钮获焦状态。测试使用编辑器数据，不代表手机到 TV 的传输和实际操控手感已验收。

`VirtualPadTests` 中部分映射用例显式传入 30° 满量程，用于验证映射函数。游戏实际参数为 60°，见前文调用及适配器源码。

Android 运行日志使用 `[POLYRACE_PAD]` 标签，记录连接变化、采集请求受理、motion 支持与有效性、序列号、角度、按键、hat、转向和当前选中按钮。构建日志使用 `[TV_EXPORT]` 标签。

联调时先采集日志，再检查菜单导航、A/B、暂停、倾斜方向、按住 A 同时转向、松键、断连、切后台和重连。转向异常时，先比较 `motionSupported`、`requested`、`valid`、`degrees` 和 `steering`，再判断问题位于采集、宿主快照还是游戏映射。

本地已有记录包含 2026 年 12 月 9 日的 24 项输入 EditMode 检查通过、Android 导出成功和 TV 导出结构校验通过。相关证据目录位于开发机，未随仓库发布；这些记录不能代替你所用宿主、手机和 TV 的兼容性验收。

## 代码与背景资料

| 文件 | 用途 |
| --- | --- |
| [TvVirtualPadInput.cs](Assets/Scripts/Game/Input/TvVirtualPadInput.cs) | 输入轮询、菜单设备、赛车映射和生命周期 |
| [InputManager.cs](Assets/Scripts/Game/Input/InputManager.cs) | 挂载适配器，接入游戏原有输入入口 |
| [FlowManager.cs](Assets/Scripts/Game/FlowManager.cs) | 赛车控制和自动油门切换 |
| [VirtualPadTests.cs](Assets/Tests/Editor/VirtualPadTests.cs) | 编辑器输入与按钮状态检查 |
| [虚拟手柄与传感器接入记录](Docs/虚拟手柄与传感器接入-20261208.md) | 实施范围、参数调整和历史验证记录 |
| [Unity 2019 TV 迁移记录](Docs/Unity2019-TV迁移记录.md) | 引擎与依赖兼容调整 |
| [低性能 TV 渲染优化记录](Docs/低性能TV渲染优化-20261208.md) | 既有渲染适配及其验证限制 |

本分支还保留游戏汉化和 Mali-G52 渲染适配。迁移其他游戏时，主要参考输入适配器与 motion 源码，并按目标游戏替换动作映射、座位选择和生命周期挂载位置。

## 原作与许可

PolyRace 原作为 Vincent Themereau 开发的低多边形赛车游戏，包含程序化赛道和 4 种赛车。原仓库移除了每日赛、任务和挑战等在线功能。

原项目采用 [MIT 许可证](License)。请保留原作者版权声明和许可证。第三方代码、模型、音效、音乐及字体的来源见 [原始 README](README.md#credits) 及各自许可文件；内嵌依赖也保留各自许可。

原作者及资源贡献者包括 Vincent Themereau、Buryat Sky 和 Gabe Castro。顽皮狮接入代码展示虚拟手柄与手机传感器用法，原游戏及资源归属保持原样。
