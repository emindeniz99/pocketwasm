// What the door uses of UnityEngine, and what a guest does with it. An assembly of its own with the name of Unity's, for the door looks at the names of assemblies.
using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector3
    {
        public float x,
            y,
            z;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static Vector3 one => new Vector3(1, 1, 1);
        public float magnitude => (float)Math.Sqrt(x * x + y * y + z * z);

        public static Vector3 operator +(Vector3 a, Vector3 b)
        {
            return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        }
    }

    public class Object
    {
        bool gone;
        public string name { get; set; } = "";
        internal int secret = 5;

        public static bool operator ==(Object a, Object b)
        {
            return ReferenceEquals(a, b)
                || (ReferenceEquals(a, null) || a.gone) && (ReferenceEquals(b, null) || b.gone);
        }

        public static bool operator !=(Object a, Object b)
        {
            return !(a == b);
        }

        public override bool Equals(object other)
        {
            return ReferenceEquals(this, other);
        }

        public override int GetHashCode()
        {
            return 1;
        }

        public static void Destroy(Object o)
        {
            o.gone = true;
        }

        public static void DontDestroyOnLoad(Object o) { }
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
        public Transform transform => gameObject.transform;

        public Component GetComponent(Type type)
        {
            return gameObject.GetComponent(type);
        }
    }

    public class Transform : Component
    {
        public readonly List<Transform> Below = new List<Transform>();
        public Vector3 localScale { get; set; }

        public Transform Find(string path)
        {
            Transform t = this;
            foreach (string one in path.Split('/'))
                t = t?.Below.Find(x => x.gameObject.name == one);
            return t;
        }
    }

    public class MonoBehaviour : Component
    {
        public static readonly List<IEnumerator> Running = new List<IEnumerator>();

        public Coroutine StartCoroutine(IEnumerator routine)
        {
            Running.Add(routine);
            return null;
        }

        // What Unity does in a frame.
        public static void Frame()
        {
            foreach (IEnumerator one in Running.ToArray())
                if (!one.MoveNext())
                    Running.Remove(one);
        }
    }

    public class Coroutine { }

    public class GameObject : Object
    {
        public readonly List<Component> All = new List<Component>();
        public Transform transform { get; }
        public bool activeSelf { get; private set; } = true;

        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform { gameObject = this };
            All.Add(transform);
        }

        public T AddComponent<T>()
            where T : Component, new()
        {
            return (T)AddComponent(typeof(T));
        }

        public Component AddComponent(Type type)
        {
            var c = (Component)Activator.CreateInstance(type, true);
            c.gameObject = this;
            All.Add(c);
            return c;
        }

        public Component GetComponent(Type type)
        {
            return All.Find(type.IsInstanceOfType);
        }

        public Component GetComponentInChildren(Type type, bool inactive)
        {
            Component c = GetComponent(type);
            foreach (Transform t in transform.Below)
                c = c ?? t.gameObject.GetComponentInChildren(type, inactive);
            return c;
        }

        public void SetActive(bool on)
        {
            activeSelf = on;
        }

        public static GameObject Find(string path)
        {
            return SceneManagement.SceneManager.Kept.Find(x => x.name == path);
        }
    }

    public static class Application
    {
        public static string Opened;
        public static string version => "3.0";

        public static void OpenURL(string address)
        {
            Opened = address;
        }
    }

    public static class Security
    {
        public static string Load(byte[] bytes)
        {
            return "loaded";
        }
    }

    class Hidden
    {
        public static int Number = 1;
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        internal GameObject[] Roots;

        public GameObject[] GetRootGameObjects()
        {
            return Roots;
        }
    }

    public static class SceneManager
    {
        public static readonly List<GameObject> Roots = new List<GameObject>(),
            Kept = new List<GameObject>();
        public static int sceneCount => 1;

        public static Scene GetSceneAt(int i)
        {
            return new Scene { Roots = Roots.ToArray() };
        }
    }
}

namespace UnityEngine.Windows
{
    public static class File
    {
        public static bool Exists(string path)
        {
            return true;
        }
    }
}
