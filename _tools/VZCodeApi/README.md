# VZCodeApi

[`Vz.cs`](Vz.cs) 提供 Vizzy 变量读写、飞行控制和异步等待等脚本接口。模组清单在 `VZCode.dll` 之前加载 `Assets/Plugins/VZCodeApi.dll`。只改主模组时可直接使用仓库里的插件。

先按[构建说明](../../BUILDING.md)准备 ModTools。安装能运行 Unity 随附 Roslyn 编译器的 `dotnet` 运行时，在仓库根目录执行下面的 PowerShell 命令。请把示例路径改成自己安装的 Unity **Editor 目录**。

```powershell
.\_tools\VZCodeApi\BuildApi.ps1 -UnityEditor 'D:\Unity\2022.3.62f3c1\Editor'
```

脚本只写入 `_build/api/VZCodeApi.dll`。确认编译成功并准备更新插件时，关闭 Unity，再运行以下命令同步两份 DLL。重新打开 Unity 后重新构建模组。

```powershell
Copy-Item -LiteralPath .\_build\api\VZCodeApi.dll -Destination .\Assets\Plugins\VZCodeApi.dll -Force
Copy-Item -LiteralPath .\_build\api\VZCodeApi.dll -Destination .\_tools\VZCodeApi\VZCodeApi.dll -Force
```

## English

[`Vz.cs`](Vz.cs) implements the script API for Vizzy variables, flight controls and async waits. The mod loads `Assets/Plugins/VZCodeApi.dll` before `VZCode.dll`. Rebuild the plugin only if you change the API.

Follow the [ModTools setup](../../BUILDING.md#english) and install a `dotnet` runtime compatible with Unity's Roslyn compiler. Run the first PowerShell command above from the repository root, substituting your Unity **Editor directory**. It builds into `_build/api` without replacing the installed plugin.

After a successful build, close Unity and run both copy commands to update the two tracked copies. Reopen Unity and rebuild the mod. The older `build.rsp` uses machine-specific paths and is not used by this script.
