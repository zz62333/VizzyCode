# 构建 VZCode

[English](#english) · [安装与第一次飞行](README.md) · [脚本 API](_tools/VZCodeApi/README.md)

## 准备 Unity 工程

1. 下载本仓库，保留 `Assets`、`Packages`、`ProjectSettings` 和 `_tools` 的相对位置。[工程版本](ProjectSettings/ProjectVersion.txt)为 Unity **2022.3.62f3c1**，本仓库的自动构建目标是 **Windows x64**。
2. 从本机游戏安装目录的 `ModTools` 找到 `SimpleRockets2_ModTools.unitypackage`。工具不随仓库分发。可参考 [Jundroo 官方教程](https://www.simplerockets.com/Forums/View/31506)安装 Unity 的 Mono 构建组件并导入工具。1.0 使用游戏 **1.4.203.0** 对应的工具。
3. 建议先在同版本 Unity 空工程中导入工具，把生成的 `Assets/ModTools` 文件夹复制到此工程的 `Assets` 下。保留仓库里的 `ModTools.meta`、`ModData.asset` 和 `VZCode.asmdef`。检查 `Assets/ModTools/Assemblies/EditorAssemblies` 下是否有 `ModApi.dll`、`ModApi.Core.dll` 和 `ModApi.Editor.dll`。
4. 用 Unity Hub 打开包含 `Assets` 的仓库根目录，等待 [Packages](Packages/manifest.json) 依赖还原。已包含编译好的 `VZCodeApi.dll`。修改了 `Vz.cs` 时，先按 [API 构建说明](_tools/VZCodeApi/README.md) 更新插件。

## 生成和验证模组

[自动构建脚本](Assets/Editor/AutoBuildVZCode.cs) 在编辑器加载后调用 Mod Builder。检查 Console 中的 `[AutoBuildVZCode] result=True`、`exists=True` 以及目标文件 `_build/VZCode.sr2-mod` 的更新时间。

- **没有重新构建**　脚本以 `Temp/autobuild_vzcode.flag` 防止重复执行。修复编译或导入错误后，关闭 Unity，若该标记仍在，仅删除这个标记再重开工程。也可以在游戏的 Mod Builder 窗口手动构建。
- **找不到 ModApi**　检查是否多嵌套了一层 `ModTools` 目录，以及工具版本是否匹配。无需提交游戏 DLL、Unity 缓存或生成的解决方案。
- **实机检查**　按[安装说明](README.md)在备份过的环境里测试。新建表达式、编译、保存、重开，再进入飞行确认消息。升级时另用旧载具副本检查加载和保存。

## 可选的发布压缩包

在仓库根目录用 Python 3 运行。脚本可用 `--mod` 指定其他输入文件，默认读取 `_build/VZCode.sr2-mod`。成功后会替换现有的 `_build/VZCode-release.zip`。

```powershell
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install UnityPy==1.25.4
.\.venv\Scripts\python.exe .\_tools\PackageRelease.py
```

[打包脚本](_tools/PackageRelease.py)核对清单、内置程序集、脚本权限提醒、ALGLIB 源码压缩包及其 DLL，并生成 `SHA256SUMS.txt`。压缩包内含玩家说明和第三方文件，VZCode 工程源码另存于本仓库。发布时请记录对应的 Git 提交和成品校验值。

## English

1. Use **Unity 2022.3.62f3c1** and the ModTools that match the game. Version 1.0 was built with tools from game version **1.4.203.0**. See the [official setup tutorial](https://www.simplerockets.com/Forums/View/31506) for Unity Mono build support and package import.
2. Import `ModTools/SimpleRockets2_ModTools.unitypackage` from your game installation into a separate, empty Unity project. Copy its `Assets/ModTools` folder into this checkout's `Assets` directory. Keep the tracked `ModTools.meta`, `ModData.asset` and `VZCode.asmdef`. Confirm that `Assets/ModTools/Assemblies/EditorAssemblies/ModApi.Editor.dll` exists.
3. Open the repository root in Unity Hub. Wait for package restore and compilation. The script API plugin is included. If you change `Vz.cs`, follow the [API rebuild steps](_tools/VZCodeApi/README.md#english).
4. The editor hook targets **Windows x64**. Check the Console for `[AutoBuildVZCode] result=True` and `exists=True`. Confirm the timestamp on `_build/VZCode.sr2-mod`. To retry after fixing an import or compilation failure, close Unity, remove only `Temp/autobuild_vzcode.flag` if present and reopen the project. You can also use the game's Mod Builder window.
5. Follow the [first flight example](README.md#english) on a backed-up save. Save, reopen and fly the craft. Test migration on copies of older craft.

For an optional player ZIP, run the Python 3 commands above from the repository root. Pass `--mod` to select a different input. The packager verifies the manifest, assemblies, warnings and ALGLIB archive, then writes checksums and replaces `_build/VZCode-release.zip`. Keep the matching source commit alongside the build checksum. The project source lives in this repository.
