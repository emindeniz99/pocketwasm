// What a new project of Unity builds with when nobody chooses. Put it into Assets/Editor of an empty project of each editor and run:
//   Unity -batchmode -quit -projectPath PROJECT -executeMethod Defaults.Print -logFile - | grep DEFAULT
// Then build once for Android with IL2CPP, and look what il2cpp was given:
//   grep -rhoE -- "--(generics-option|code-generation-option|configuration|emit-null-checks|enable-array-bounds-check|incremental-g-c-time-slice)[^\" ]*" PROJECT/Library/Bee | sort | uniq -c
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class Defaults
{
    public static void Print()
    {
        foreach (NamedBuildTarget one in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS })
            Debug.Log(
                "DEFAULT "
                    + Application.unityVersion
                    + " "
                    + one.TargetName
                    + ": "
                    + PlayerSettings.GetScriptingBackend(one)
                    + ", stripping "
                    + PlayerSettings.GetManagedStrippingLevel(one)
                    + ", C++ "
                    + PlayerSettings.GetIl2CppCompilerConfiguration(one)
                    + ", code generation "
                    + PlayerSettings.GetIl2CppCodeGeneration(one)
                    + ", API "
                    + PlayerSettings.GetApiCompatibilityLevel(one)
                    + ", more arguments '"
                    + PlayerSettings.GetAdditionalIl2CppArgs()
                    + "'"
            );
        Debug.Log(
            "DEFAULT Android: "
                + PlayerSettings.Android.targetArchitectures
                + ", from API "
                + (int)PlayerSettings.Android.minSdkVersion
                + "; incremental collector "
                + PlayerSettings.gcIncremental
        );
    }
}
