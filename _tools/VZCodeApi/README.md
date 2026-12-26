# VZCodeApi

`Vz.cs` is the source of `Assets/Plugins/VZCodeApi.dll`, the small runtime API that
C# expressions use to read/write Vizzy variables.

The mod ships the compiled DLL as a plugin. After editing `Vz.cs`, run these
commands from `_tools/VZCodeApi` to rebuild it.

```powershell
dotnet "D:\Unity\2022.3.62f3c1\Editor\Data\DotNetSdkRoslyn\csc.dll" -noconfig "@build.rsp"
Copy-Item .\VZCodeApi.dll "..\..\Assets\Plugins\VZCodeApi.dll" -Force
```

`build.rsp` uses relative paths for project files. If the Unity installation
moves, update the Unity paths using the `<Reference>` entries in `VZCode.csproj`.

The mod manifest loads `VZCodeApi.dll` before `VZCode.dll`. The expression compiler
references the assembly that defines `Vz`.
