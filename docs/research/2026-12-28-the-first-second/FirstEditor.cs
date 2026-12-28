// A sound and an effect for the test, and the build of NightEditor.cs.
using UnityEditor;
using UnityEngine;

public static class FirstEditor
{
    public static void Prepare()
    {
        var o = new GameObject("spark");
        o.AddComponent<ParticleSystem>();
        PrefabUtility.SaveAsPrefabAsset(o, "Assets/Resources/events/spark.prefab");
        NightEditor.Prepare();
    }
}
