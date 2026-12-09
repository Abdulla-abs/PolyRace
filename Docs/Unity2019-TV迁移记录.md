# Unity 2019 TV 导出验证

## 范围与基线

来源：[PolyRace](https://github.com/vthem/PolyRace)。基线为 `7f61396`，原编辑器版本为 `2020.3.25f1`。
工作目录为 `F:/unity_project/PolyRace`。分支为 `feature/unity-2019-tv-export`。
仅调整引擎、包兼容及构建配置，保留原有场景、资源和玩法。

## UI 变更清单

无，保持现有 UI 与交互。

## 验收条件

使用 Unity 2019.4.41f2 编译并导出 Android 工程。
配置为 API 19、ARMv7 和 IL2CPP。检查原生库、metadata、资源版本及 unity-classes.jar。
构建成功只证明可导出。TV 真机帧率、显示效果和操作兼容需要单独验证。

## 验证步骤

1. 使用目标编辑器导入资源并编译，完整日志写入相邻 PolyRace-verification/logs 目录。
2. 通过批处理入口导出到 PolyRace-verification/android-export。
3. 按 TV UnityExportReader 的规则校验导出产物，并核对场景和资源差异。

## 兼容调整

TextMeshPro 使用 2.1.6，Timeline 使用 1.2.18。
编辑器工具包切到目标编辑器配套版本，Input System 1.2.0 和 Post Processing 3.0.3 保留。
以上依赖包内嵌到 Packages，保留包内源码、GUID 和许可，便于复现导入。
MeshFragmentation v1.0.2（`13aaa92`）也内嵌到 Packages，最低引擎声明改为 2019.4，程序集增加 Android 平台。
碎片插件源码保持不变，已经通过目标编辑器和 Android 脚本编译。

Unity 2020 的 `activeInputHandler: 1` 在 Unity 2019 中对应以下两项：

```yaml
enableNativePlatformBackendsForNewInputSystem: 1
disableOldInputManagerSupport: 1
```

这两项保持原工程仅使用新输入系统的行为，不改按键映射和 UI 导航。
ProjectSettings 和 GraphicsSettings 的其他格式差异为目标编辑器自动序列化的结果。
新增 `Assets/Editor/TvExport.cs` 仅供批处理检查和导出，不进入游戏运行逻辑。

## 本机环境与复现命令

编辑器路径为 `F:/unity_editer/2019.4.41f2/Editor/Unity.exe`，使用其自带 Android SDK、NDK 和 OpenJDK。
当前命令环境缺少 `ALLUSERSPROFILE`，会使原版 Package Manager 返回路径参数为 undefined。
构建脚本仅为本次进程将该变量设为 `ProgramData`，没有修改系统环境或编辑器安装目录。

9 个 `.blend` 文件使用相邻验证目录内的便携 Blender 3.0.1 导入。
构建期间临时注册专用文件关联，构建脚本退出时恢复原关联。

```powershell
& F:/unity_project/PolyRace-verification/run-export.ps1 -Run export-final
python F:/unity_project/PolyRace-verification/verify-export.py F:/unity_project/PolyRace-verification/android-export/unityLibrary
```

该操作只导出 Android 工程，不创建模拟器，也不部署到 TV。

## 已完成的检查

- Unity 2019 编辑器及 Android Player 脚本编译通过。
- 9 个 Blender 模型均包含网格，主场景和所有 Prefab 的缺失脚本数为 0。
- 原仓库已有 `Assets` 文件无差异，包括场景、Prefab、模型、材质、UI 和玩法脚本。
- 最终 Android 导出成功，Unity 退出码为 0，错误数为 0，警告数为 32；依据 TV `UnityExportReader.kt` 复核的 20 项文件检查全部通过。
- 精确匹配 Unity 2019.4.41f2、ARMv7 ELF、IL2CPP metadata v24、宿主 JAR 和原版 Activity 指纹；没有额外原生或 Java 插件。

构建存在 SDK 仓库 XML 命名空间映射和移动端多像素灯性能等警告，保留原画质配置。
构建成功不代表真机画面、帧率和输入已验收；这些需要在 TV 上单独验证。

## 当前状态

2026-12-08 已完成降级和 Android 工程导出。最终日志为 `PolyRace-verification/logs/export-05-final.log`。
可供 TV 导入的目录为 `PolyRace-verification/android-export/unityLibrary`。
源文件核对记录为 `source-integrity.json`，产物校验报告为 `tv-export-verification.json`，均位于相邻 `PolyRace-verification` 目录。
工作保留在本地任务分支，尚未提交或推送。

自动审批拒绝了临时 `PolyRace-verification/tools/upm-diagnostic` 目录的清理，返回原因为 `blocked by policy`。
该目录保留，不用于最终构建；最终构建使用原版 Unity Package Manager。
