# VZCode 随附组件 / Third-party components

下表列出各组件的来源及各自的许可。Each entry describes the license and origin of that component.

| 组件 / Component | 文件 / Files | 上游 / Upstream |
| --- | --- | --- |
| ALGLIB 4.08.0 Free Edition, GPL-2.0-or-later | [源码与 GPL v2/v3 / Source and licenses](ALGLIB/alglib-4.08.0.csharp.gpl.zip) · [GPL v3](../Assets/Plugins/ALGLIB/LICENSE.txt) · [用法 / Usage](../Assets/Plugins/ALGLIB/README.txt) | [授权 / License](https://www.alglib.net/download.php) · [原始下载 / Download](https://www.alglib.net/translator/re/alglib-4.08.0.csharp.gpl.zip) |
| Math.NET Numerics 5.0.0, MIT | [许可 / License](../Assets/Plugins/MathNet.Numerics/LICENSE.txt) · [用法 / Usage](../Assets/Plugins/MathNet.Numerics/README.txt) | [NuGet](https://www.nuget.org/packages/MathNet.Numerics/5.0.0) |
| Harmony 2.4.3.0，MIT | [许可](Harmony/LICENSE.txt) | [Harmony](https://github.com/pardeike/Harmony/blob/master/LICENSE) |
| Mono.CSharp 4.6.57.0，Unity 2022.3 随附版本 | [许可说明](Mono.CSharp/COPYING) · [Mono 许可全文](Mono.CSharp/LICENSE.txt) · [作者](Mono.CSharp/AUTHORS) | [Unity Mono](https://github.com/Unity-Technologies/mono/tree/unity-2022.3-mbe/mcs) |

## 核对 ALGLIB / Verify ALGLIB

解压 ALGLIB 原始压缩包。C# 源码位于 `alglib-csharp/lib-csharp-core/src/`，模组中使用的未修改程序集为同目录上一级的 `alglib408gpl_net2.dll`。压缩包还保留了上游测试与手册。打包脚本逐字节比对原始压缩包、项目及成品模组中的这份 DLL。

The upstream archive contains `alglib-csharp/gpl2.txt`, `alglib-csharp/gpl3.txt` and the C# sources under `alglib-csharp/lib-csharp-core/src/`. The packager compares the original `alglib408gpl_net2.dll` with both the project plugin and the mod payload.

- 源码压缩包 SHA-256 为 `4a010107f50044ba0ce58a6342bd381b358c4a8946122244da7bdd4b65d473f1`
- DLL SHA-256 为 `b905775d2ea310ee1f948eb2d7130e09c02c6fa40351fc08b36c7e668c41f1d3`

重新分发时请保留对应源码、版权声明和许可文件，并核对适用于完整分发内容的授权条件。
