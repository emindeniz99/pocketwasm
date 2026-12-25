// The types of UnityEngine and UnityEditor that the package uses, from the 2022.3 Scripting API. This is no engine: Scene calls the messages of the components, and Resources asks the importer.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
	public struct Vector3
	{
		public float x, y, z;
		public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
	}

	public class Object
	{
		public string name { get; set; } = "";
		public static void Destroy(Object o)
		{
			if (o is Component c) { Scene.Send(c, "OnDestroy"); Scene.All.Remove(c); }
		}
	}

	public class ScriptableObject : Object { public static T CreateInstance<T>() where T : ScriptableObject, new() { return new T(); } }
	public class Component : Object { public GameObject gameObject; public Transform transform { get { return gameObject.transform; } } }
	public class Behaviour : Component { }
	public class Transform : Component { public Vector3 position { get; set; } }
	public class Coroutine { }

	public class MonoBehaviour : Behaviour
	{
		internal bool HasStarted;
		public Coroutine StartCoroutine(IEnumerator routine) { Scene.Routines.Add(routine); return null; }
	}

	public class GameObject : Object
	{
		public Transform transform { get; }
		public GameObject(string name = "") { this.name = name; transform = new Transform { gameObject = this }; Scene.Made.Add(this); }
		public T AddComponent<T>() where T : Component, new() { var c = new T { gameObject = this }; Scene.All.Add(c); Scene.Send(c, "Awake"); return c; }
		public static GameObject CreatePrimitive(PrimitiveType type) { return new GameObject(type.ToString()); }
	}

	public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube }

	public static class Time { public static float deltaTime { get { return 0.25f; } } }
	public static class Application { public static string persistentDataPath { get { return Path.GetFullPath("persistent"); } } }

	public static class Debug
	{
		public static readonly List<string> Lines = new List<string>();
		public static void Log(object message) { Lines.Add(message + ""); }
		public static void Log(object message, Object context) { Lines.Add(message + ""); }
		public static void LogWarning(object message, Object context) { Lines.Add("Warning: " + message); }
		public static void LogError(object message, Object context) { Lines.Add("Error: " + message); }
	}

	public static class Resources
	{
		public static T Load<T>(string path) where T : Object
		{
			string file = Directory.GetFiles("Assets", path + ".*", SearchOption.AllDirectories).First(f => !f.EndsWith(".meta") && !f.EndsWith(".txt"));
			return (T)(Object)Scene.Import(file);
		}
	}

	[AttributeUsage(AttributeTargets.Class)] public class AddComponentMenu : Attribute { public AddComponentMenu(string menuName) { } }
	[AttributeUsage(AttributeTargets.Field)] public class SerializeField : Attribute { }
	[AttributeUsage(AttributeTargets.Field)] public class HideInInspector : Attribute { }
	[AttributeUsage(AttributeTargets.Field)] public class TooltipAttribute : Attribute { public TooltipAttribute(string tooltip) { } }

	public struct Hash128
	{
		string text;
		public static Hash128 Compute(string data) { return new Hash128 { text = data }; }
		public override string ToString() { return text; }
	}

	public class GUILayoutOption { }
	public class GUIStyle { }
	public static class GUILayout
	{
		public static string Press; // the button that the next look at the page presses
		public static GUILayoutOption ExpandWidth(bool expand) { return null; }
		public static bool Button(string text, params GUILayoutOption[] options) { return !UnityEditor.EditorGUI.IsDisabled && text == Press; }
	}

	// What Unity's loop does with the components.
	public static class Scene
	{
		public static readonly List<Component> All = new List<Component>();
		public static readonly List<GameObject> Made = new List<GameObject>();
		public static readonly List<IEnumerator> Routines = new List<IEnumerator>();
		public static Func<string, Object> Import;

		public static void Send(Component c, string message)
		{
			MethodInfo m = c.GetType().GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
			if (m != null) ((Action)m.CreateDelegate(typeof(Action), c))();
		}

		public static void Frame()
		{
			foreach (Component c in All.ToArray())
			{
				if (!(c is MonoBehaviour b)) continue;
				if (!b.HasStarted) { b.HasStarted = true; Send(b, "Start"); }
				Send(b, "Update");
			}
			foreach (IEnumerator r in Routines.ToArray()) if (!r.MoveNext()) Routines.Remove(r);
		}

		public static void Clear() { All.Clear(); Made.Clear(); Routines.Clear(); Debug.Lines.Clear(); }
	}
}

namespace UnityEngine.Networking
{
	public class UnityWebRequestAsyncOperation { }
	public class DownloadHandler { public byte[] data { get; internal set; } }

	public class UnityWebRequest : IDisposable
	{
		public static readonly Dictionary<string, byte[]> Server = new Dictionary<string, byte[]>();
		public static int Asked;
		public enum Result { InProgress, Success, ConnectionError, ProtocolError, DataProcessingError }
		string url;
		public Result result { get; private set; }
		public string error { get; private set; }
		public DownloadHandler downloadHandler { get; } = new DownloadHandler();
		public static UnityWebRequest Get(string uri) { return new UnityWebRequest { url = uri }; }
		public UnityWebRequestAsyncOperation SendWebRequest()
		{
			Asked++;
			if (Server.TryGetValue(url, out byte[] file)) { result = Result.Success; downloadHandler.data = file; }
			else { result = Result.ProtocolError; error = "HTTP/1.1 404 Not Found"; }
			return new UnityWebRequestAsyncOperation();
		}
		public void Dispose() { }
	}
}

namespace UnityEditor
{
	public class InitializeOnLoadMethodAttribute : Attribute { }
	public class CustomEditor : Attribute { public CustomEditor(Type inspectedType) { } }
	public class Editor : UnityEngine.Object { public UnityEngine.Object target { get; set; } public virtual void OnInspectorGUI() { } }
	public static class AssetDatabase { public static readonly Dictionary<string, string> Known = new Dictionary<string, string>(); public static void RegisterCustomDependency(string dependency, UnityEngine.Hash128 hashOfValue) { Known[dependency] = hashOfValue + ""; } }
	public enum SettingsScope { User, Project }
	public class SettingsProviderAttribute : Attribute { }

	public class SettingsProvider
	{
		public SettingsProvider(string path, SettingsScope scopes, IEnumerable<string> keywords = null) { settingsPath = path; }
		public string settingsPath { get; }
		public Action<string> guiHandler { get; set; }
	}

	public enum BuildTargetGroup { Standalone = 1, iOS = 4, Android = 7, WebGL = 13 }
	public static class EditorUserBuildSettings { public static BuildTargetGroup selectedBuildTargetGroup { get { return BuildTargetGroup.Android; } } }
	public enum ManagedStrippingLevel { Disabled, Low, Medium, High, Minimal }

	public static class PlayerSettings
	{
		public static readonly Dictionary<string, string[]> Defines = new Dictionary<string, string[]>();
		public static ManagedStrippingLevel Stripping = ManagedStrippingLevel.Minimal;
		public static ManagedStrippingLevel GetManagedStrippingLevel(Build.NamedBuildTarget buildTarget) { return Stripping; }
		public static void GetScriptingDefineSymbols(Build.NamedBuildTarget buildTarget, out string[] defines) { if (!Defines.TryGetValue(buildTarget.TargetName, out defines)) defines = new string[0]; }
		public static void SetScriptingDefineSymbols(Build.NamedBuildTarget buildTarget, string[] defines) { Defines[buildTarget.TargetName] = defines; }
	}

	public static class EditorStyles { public static UnityEngine.GUIStyle wordWrappedMiniLabel { get { return null; } } public static UnityEngine.GUIStyle wordWrappedLabel { get { return null; } } }

	public static class EditorGUILayout
	{
		public static readonly List<string> Shown = new List<string>();
		public static string Click; // the tick that the next look at the page changes
		public static bool ToggleLeft(string label, bool value, params UnityEngine.GUILayoutOption[] options) { Shown.Add((value ? "[x] " : "[ ] ") + label); return Click != null && label.StartsWith(Click, StringComparison.Ordinal) ? !value : value; }
		public static void LabelField(string label, UnityEngine.GUIStyle style, params UnityEngine.GUILayoutOption[] options) { Shown.Add(label); }
		public static void Space() { }
		public static int Choose = -1; // what the next look at the page chooses
		public static int Popup(string label, int selectedIndex, string[] displayedOptions, params UnityEngine.GUILayoutOption[] options)
		{
			int now = Choose < 0 ? selectedIndex : Choose;
			Choose = -1;
			Shown.Add(label + ": " + displayedOptions[now]);
			return now;
		}
	}

	public static class EditorGUI
	{
		public static int indentLevel { get; set; }
		public static bool IsDisabled;
		public struct DisabledScope : IDisposable
		{
			public DisabledScope(bool disabled) { IsDisabled = disabled; }
			public void Dispose() { IsDisabled = false; }
		}
	}
}

namespace UnityEditor.Build
{
	public struct NamedBuildTarget
	{
		public static readonly NamedBuildTarget Standalone = new NamedBuildTarget { TargetName = "Standalone" }, Server = new NamedBuildTarget { TargetName = "Server" }, iOS = new NamedBuildTarget { TargetName = "iPhone" },
			Android = new NamedBuildTarget { TargetName = "Android" }, WebGL = new NamedBuildTarget { TargetName = "WebGL" };
		public string TargetName { get; private set; }
		public static NamedBuildTarget FromBuildTargetGroup(BuildTargetGroup group) { return new NamedBuildTarget { TargetName = group.ToString() }; }
	}
}

namespace UnityEditor.AssetImporters
{
	public class ScriptedImporterAttribute : Attribute { public ScriptedImporterAttribute(int version, string ext) { } }
	public abstract class ScriptedImporter { public abstract void OnImportAsset(AssetImportContext ctx); }

	public class AssetImportContext
	{
		public string assetPath { get; }
		public UnityEngine.Object mainObject { get; private set; }
		public AssetImportContext(string path) { assetPath = path; }
		public void AddObjectToAsset(string identifier, UnityEngine.Object obj) { }
		public void SetMainObject(UnityEngine.Object obj) { mainObject = obj; obj.name = Path.GetFileNameWithoutExtension(assetPath); }
		public void DependsOnCustomDependency(string dependency) { if (!AssetDatabase.Known.ContainsKey(dependency)) throw new InvalidOperationException("nobody registered " + dependency); }
		public void LogImportError(string msg, UnityEngine.Object obj = null) { UnityEngine.Debug.Lines.Add("Import error: " + msg); }
	}
}
