#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class AutoBuildVZCode
{
    static AutoBuildVZCode()
    {
        EditorApplication.delayCall += BuildOnce;
    }

    public static void BuildOnce()
    {
        const string flag = "Temp/autobuild_vzcode.flag";
        if (File.Exists(flag))
        {
            return;
        }

        File.WriteAllText(flag, "building");
        try
        {
            Type windowType = Type.GetType("ModApi.Editor.ModBuilderWindow, ModApi.Editor");
            if (windowType == null)
            {
                Debug.LogError("[AutoBuildVZCode] ModBuilderWindow type not found.");
                return;
            }

            EditorWindow window = EditorWindow.GetWindow(windowType);
            FieldInfo buildId = FindField(windowType, "_buildId");
            if (buildId != null)
            {
                buildId.SetValue(window, Guid.NewGuid());
            }

            MethodInfo build = FindMethod(windowType, "BuildAssetBundles");
            if (build == null)
            {
                Debug.LogError("[AutoBuildVZCode] BuildAssetBundles not found.");
                return;
            }

            string assemblyName = typeof(AutoBuildVZCode).Assembly.GetName().Name;
            string target = Path.GetFullPath(Path.Combine("_build", assemblyName + ".sr2-mod"));
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            object result = build.Invoke(window, new object[]
            {
                target,
                new BuildTarget[] { BuildTarget.StandaloneWindows64 },
                false
            });

            Debug.Log("[AutoBuildVZCode] result=" + result + " target=" + target +
                " exists=" + File.Exists(target));
        }
        catch (Exception ex)
        {
            Debug.LogError("[AutoBuildVZCode] " + ex);
        }
    }

    private static MethodInfo FindMethod(Type type, string name)
    {
        for (Type current = type; current != null; current = current.BaseType)
        {
            MethodInfo method = current.GetMethod(
                name,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (method != null)
            {
                return method;
            }
        }

        return null;
    }

    private static FieldInfo FindField(Type type, string name)
    {
        for (Type current = type; current != null; current = current.BaseType)
        {
            FieldInfo field = current.GetField(
                name,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field != null)
            {
                return field;
            }
        }

        return null;
    }
}
#endif
