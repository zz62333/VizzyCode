ALGLIB 4.08 (Free Edition) - alglib408gpl_net2.dll

跨平台数值分析库，VizzyCode 的 C# 表达式用它求解凸优化问题
（minqp：凸二次规划；minlbfgs：无约束/对偶问题的 L-BFGS）。

程序集名称: alglib408gpl_net2
命名空间/类: alglib（例如 alglib.minqpcreate、alglib.minlbfgsoptimize）
官方主页: https://www.alglib.net/
下载来源: https://www.alglib.net/translator/re/alglib-4.08.0.csharp.gpl.zip

许可证: GNU General Public License v2 或更高版本（GPLv2+）。
随附 LICENSE.txt 是 GPLv3 全文；本 mod 原样附带未修改的官方 DLL，
如果重新分发本 mod，请保留本说明和 LICENSE.txt，并遵守 GPL 条款。

使用示例（用户 C# 表达式内）：

    alglib.minqpstate qp;
    alglib.minqpcreate(6, out qp);
    alglib.minqpsetquadraticterm(qp, hessian, true);   // 凸二次项 H
    alglib.minqpsetlinearterm(qp, linear);             // 线性项 f
    alglib.minqpsetlc(qp, constraints, kinds);         // 等式/不等式约束
    alglib.minqpoptimize(qp);
    alglib.minqpreport qpReport;
    alglib.minqpresults(qp, out solution, out qpReport);

    alglib.minlbfgsstate state;
    alglib.minlbfgscreate(6, 6, x0, out state);
    alglib.minlbfgssetcond(state, 1e-10, 0.0, 0.0, 90);
    alglib.minlbfgsoptimize(state, gradientDelegate, null, null);
