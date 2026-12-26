Math.NET Numerics 5.0.0 - MathNet.Numerics.dll (net48 build)

VZCode 的 C# 表达式可以直接使用 Math.NET Numerics 进行矩阵/线性代数、
统计、插值、积分、求根、FFT 和特殊函数等数值计算。

程序集名称: MathNet.Numerics
官方主页: https://numerics.mathdotnet.com/
下载来源: https://www.nuget.org/packages/MathNet.Numerics/5.0.0
（使用 lib/net48/MathNet.Numerics.dll，避免 netstandard2.0 依赖链；
 仅使用托管代码，不包含 MKL/CUDA 等 native provider）

许可证: MIT（见随附 LICENSE.txt）。

常用命名空间:
    MathNet.Numerics                    // Constants、Trig、SpecialFunctions、Precision 等
    MathNet.Numerics.LinearAlgebra      // Matrix<T> / Vector<T> / 分解、求解
    MathNet.Numerics.Statistics         // Statistics、Correlation、Histogram
    MathNet.Numerics.Interpolation      // CubicSpline、LinearSpline 等
    MathNet.Numerics.Integration        // SimpsonRule、GaussLegendreRule 等
    MathNet.Numerics.RootFinding        // Brent、NewtonRaphson 等
    MathNet.Numerics.IntegralTransforms // Fourier（FFT）
    MathNet.Numerics.Distributions      // Normal、Uniform 等
    MathNet.Numerics.Optimization       // Bfgs、NelderMead、LevenbergMarquardt 等

注意:
1. 如果同时写 using System.Numerics; 和 using MathNet.Numerics.LinearAlgebra;，
   Vector<T> 会与 System.Numerics.Vector<T> 冲突。请用 MathNet 的完整名称，
   或在需要 Complex 时写 System.Numerics.Complex（不要整体 using System.Numerics）。
2. MathNet.Filtering 是另一个 NuGet 包（0.7.0 仍引用 MathNet.Numerics 4.9.1），
   当前没有包含，避免版本绑定问题。

使用示例（用户 C# 表达式内）:

    // 解线性方程组 A*x = b
    var A = MathNet.Numerics.LinearAlgebra.Matrix<double>.Build.DenseOfArray(
        new double[,] { { 2, 1 }, { 1, 3 } });
    var b = MathNet.Numerics.LinearAlgebra.Vector<double>.Build.Dense(new[] { 1.0, 2.0 });
    var x = A.Solve(b);

    // 统计
    double mean = MathNet.Numerics.Statistics.Statistics.Mean(values);
    double std = MathNet.Numerics.Statistics.Statistics.StandardDeviation(values);

    // 三次样条插值
    var spline = MathNet.Numerics.Interpolation.CubicSpline.InterpolateNatural(xs, ys);
    double y = spline.Interpolate(x);

    // 积分 / 求根
    double area = MathNet.Numerics.Integration.SimpsonRule.IntegrateComposite(t => t * t, 0.0, 1.0, 100);
    double root = MathNet.Numerics.RootFinding.Brent.FindRoot(t => t * t - 2.0, 0.0, 2.0);

    // FFT
    var data = new System.Numerics.Complex[n];
    // ... 填充数据 ...
    MathNet.Numerics.IntegralTransforms.Fourier.Forward(
        data, MathNet.Numerics.IntegralTransforms.FourierOptions.Default);

更完整的示例和说明见编辑器左侧「代码片段 → 数学计算（MathNet）」。
