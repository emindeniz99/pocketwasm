// Builds the app of Door.cs with what a new project of Unity has: IL2CPP, ARM64, Release. make.sh says how.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DoorEditor
{
    static NamedBuildTarget Device
    {
        get { return EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS ? NamedBuildTarget.iOS : NamedBuildTarget.Android; }
    }

    static string Given(string name, string without)
    {
        return Environment.GetEnvironmentVariable(name) ?? without;
    }

    // In a start of the editor of its own: the package is compiled anew after it.
    public static void Prepare()
    {
        PlayerSettings.SetScriptingDefineSymbols(Device, Given("DOOR_TICKS", ""));
        AssetDatabase.SaveAssets();
    }

    public static void Build()
    {
        string level = Given("DOOR_LEVEL", "Minimal"), mode = Given("DOOR_MODE", "all"), files = "Assets/Resources/door/";
        bool isLarge = File.Exists("Assets/OpenDoorMore.cs");
        // The large door has its own link.xml. With High the small one needs the line of docs/open-door.md.
        if (!isLarge)
        {
            AssetDatabase.DeleteAsset("Assets/link.xml");
            if (level == "High" && mode == "all")
                File.WriteAllText("Assets/link.xml", "<linker><assembly fullname=\"Assembly-CSharp\" preserve=\"all\"/></linker>");
        }
        File.WriteAllText(files + "mode.txt", mode);
        File.WriteAllText(files + "about.txt", (isLarge ? "large" : "small") + ", " + level + (mode == "all" ? "" : ", " + mode) + ", Unity " + Application.unityVersion);
        // The names of what the types in link.xml have, but for Unity's own code only.
        File.WriteAllText(files + "kept.txt", !isLarge ? "" : string.Join("\n",
            from a in XDocument.Load("Assets/link.xml").Root.Elements("assembly")
            where ((string)a.Attribute("fullname")).StartsWith("UnityEngine.")
            from x in a.Elements("type")
            let type = Assembly.Load((string)a.Attribute("fullname")).GetType((string)x.Attribute("fullname"), true)
            from m in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).Select(m => m.Name).Distinct()
            select type.FullName + " " + m));
        AssetDatabase.Refresh();
        PlayerSettings.SetApplicationIdentifier(Device, "org.wasmtest.door");
        PlayerSettings.productName = "OpenDoor";
        PlayerSettings.SetScriptingBackend(Device, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetManagedStrippingLevel(Device, (ManagedStrippingLevel)Enum.Parse(typeof(ManagedStrippingLevel), level));
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        // A text that only the scene knows, as in most games: no C# of the app names its class.
        var text = new GameObject("Price", typeof(UnityEngine.UI.Text));
        text.GetComponent<UnityEngine.UI.Text>().text = "5";
        text.transform.SetParent(new GameObject("Hud", typeof(Canvas)).transform);
        EditorSceneManager.SaveScene(scene, "Assets/Scene.unity");
        BuildReport r = BuildPipeline.BuildPlayer(new[] { "Assets/Scene.unity" }, Given("DOOR_OUT", "door.apk"), EditorUserBuildSettings.activeBuildTarget, BuildOptions.None);
        Debug.Log("DOOR " + File.ReadAllText(files + "about.txt") + ": " + PlayerSettings.GetManagedStrippingLevel(Device) + ", " + r.summary.result);
        if (r.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
