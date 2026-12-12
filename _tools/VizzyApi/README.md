# VizzyApi

`Vz.cs` is the source of `Assets/Plugins/VizzyApi.dll`, the small runtime API that
C# expressions use to read/write Vizzy variables.

The mod ships the compiled DLL as a plugin. Rebuild it after editing `Vz.cs`:

```powershell
dotnet "D:\Unity\2022.3.62f3c1\Editor\Data\DotNetSdkRoslyn\csc.dll" "@build.rsp"
Copy-Item .\VizzyApi.dll "..\..\Assets\Plugins\VizzyApi.dll" -Force
```

`build.rsp` contains the Unity/game reference paths for this machine. If the Unity
installation moves, regenerate it from the `<Reference>` entries of
`VizzyCode.csproj` (same references, `VizzyApi\Vz.cs` as the only source file).

Assembly identity must stay `VizzyApi, Version=0.0.0.0` so existing expressions and
`VizzyCode.dll` keep working.
