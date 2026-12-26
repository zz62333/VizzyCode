# VZCode 1.0

**在《Juno: New Origins》的 Vizzy 积木里运行 C#。** 用积木安排点火、分级和事件，用 C# 读取飞行数据、计算轨迹或编写控制器。编辑器支持中英文切换、多文件编辑、代码补全和错误定位。

[English](#english) · [示例与快捷键](Release/官网简介.md) · [从源码构建](BUILDING.md) · [第三方组件](ThirdParty/README.md) · [反馈问题](https://github.com/zz62333/VizzyCode/issues/new/choose)

> [!WARNING]
> **只加载可信的载具、飞行程序和脚本。** 飞行程序启动时会编译 C#，调用积木时会执行代码。脚本和游戏共享权限，可以读写本机文件、调用系统接口。VZCode 没有沙箱或运行前授权弹窗。使用前请检查代码并备份存档。

## 安装与升级

1. 在[游戏官方模组列表](https://www.simplerockets.com/Mods)查找 **VZCode**。安装文件是 `VZCode.sr2-mod`。GitHub 的 **Download ZIP** 下载的是 Unity 工程源码。
2. 退出游戏，备份存档和旧载具。移走旧版 `VizzyCode.sr2-mod` 和重复的 VZCode 文件。Windows 64 位用户将 `VZCode.sr2-mod` 放入下方目录。
3. 启动游戏，在模组列表启用 VZCode。升级后先用旧载具的副本测试，再保存原件。

```text
%USERPROFILE%\AppData\LocalLow\Jundroo\SimpleRockets 2\Mods
```

## 第一次飞行

在 Vizzy 的 **我的 C# 表达式** 里新建一个表达式，点击画布上的定义积木。保留默认的 `Evaluate` 方法声明和外层大括号，用下面的代码替换方法体，包括原来的 `return`。

```csharp
await 0;
double height = ctx.Craft.Data.AltitudeAboveGroundLevel;
Vz.DisplayMessage(ctx, "AGL " + height.ToString("F0") + " m", 3.0);
return height;
```

按 **Ctrl + Enter** 编译，按 **Ctrl + S** 保存。把方形 **执行** 积木接到飞行开始事件下，再把同名的圆形表达式拖进它的插槽。进入飞行后，屏幕会显示一次离地高度，持续 3 秒。

**等待高度变化时请让游戏继续刷新。** 在默认异步方法里，`await 0;` 会等到下一帧。用 `while` 等待飞行条件时，每条可能重复的路径都要能等待或退出。检查 `continue` 是否会跳过等待，并给可能达不到的目标设置超时。只写 `async` 仍可能卡死游戏。

- 编译报错时按 **Ctrl + Shift + M** 查看「问题」。飞行中报错时，打开编辑器底部的「运行错误」。
- 编辑器标题栏可以切换 **中文 / English**。重新打开 Vizzy 可刷新工具箱文字。
- [完整教程与高度超时示例](Release/官网简介.md) · [升级与草稿恢复](Release/发布帖.md) · [脚本 API 源码](_tools/VZCodeApi/Vz.cs)

## English

**Run C# inside Vizzy in Juno: New Origins.** Connect flight events to C# expressions, return values to blocks, or run a controller. The in-game editor supports multiple files, code completion and runtime error navigation.

> [!WARNING]
> **Only load craft, programs and scripts you trust.** C# compiles at flight start and runs when called. Scripts can access local files and system APIs with the game's permissions. There is no sandbox or approval prompt. Review the code and back up your saves first.

1. Look for **VZCode** in the [official mod list](https://www.simplerockets.com/Mods). GitHub's **Download ZIP** contains the Unity project. To play, use `VZCode.sr2-mod`.
2. Exit the game, back up saves and move older copies of VZCode or VizzyCode out of the Mods folder. On Windows x64, copy the mod to `%USERPROFILE%\AppData\LocalLow\Jundroo\SimpleRockets 2\Mods`. Enable it in the game and try older craft on copies first.
3. Open **My C# Expressions** in Vizzy, create an expression and click its definition. Replace the body of the default `Evaluate` method with the [example above](#第一次飞行), keeping the declaration and outer braces. Press **Ctrl + Enter** to compile and **Ctrl + S** to save.
4. Place a square **Run** block below the flight start event. Drop the matching round expression into its slot. Start a flight to see your height above ground for three seconds.

**Avoid freezing the game.** When waiting on flight conditions in a loop, use `await 0;` in the default async method to yield until the next frame. Check every `continue` path and add a timeout. The `async` keyword alone does not yield.

[Player guide](Release/README.en.md) · [Examples and shortcuts](Release/官网简介.md) · [Build from source](BUILDING.md#english) · [Report a bug](https://github.com/zz62333/VizzyCode/issues/new/choose)

## 源码与许可 / Source and licensing

| 内容 / Component | 位置 / Location |
| --- | --- |
| 模组入口与设置 / Mod entry point and settings | [Assets/Scripts](Assets/Scripts) |
| Vizzy 积木、编辑器与编译器 / Blocks, editor and compiler | [Assets/Scripts/Vizzy](Assets/Scripts/Vizzy) |
| 脚本接口 / Script API | [VZCodeApi](_tools/VZCodeApi) |
| 构建与打包 / Build and packaging | [Unity](Assets/Editor/AutoBuildVZCode.cs) · [Python](_tools/PackageRelease.py) |
| 第三方许可与 ALGLIB 源码 / Third-party notices and ALGLIB sources | [ThirdParty](ThirdParty/README.md) |

### GNU GPL v3 或更高版本 / GNU GPL v3 or later

Copyright © 2026 zz6 · `SPDX-License-Identifier: GPL-3.0-or-later`

VZCode 是自由软件。你可以遵照自由软件基金会发布的 [GNU 通用公共许可证](LICENSE)第 3 版或你选择的任何更高版本，重新分发或修改本程序。VZCode 不提供任何担保，包括对适销性或特定用途适用性的默示担保。

本声明涵盖 VZCode 模组、VZCodeApi、构建工具和测试中的原创代码。[第三方组件](ThirdParty/README.md)保留各自的许可和版权声明。游戏、Unity 和官方 ModTools 的许可不变。

VZCode is free software. You may redistribute it and modify it under the [GNU General Public License](LICENSE) as published by the Free Software Foundation, either version 3 or, at your option, any later version. VZCode comes without any warranty, including the implied warranties of merchantability or fitness for a particular purpose.

This grant covers the original code of the VZCode mod, VZCodeApi, build tools and tests. [Third-party components](ThirdParty/README.md) retain their respective licenses and notices. The licenses for the game, Unity and the official ModTools remain unchanged.
