// What the door and the game of the test use of UnityEngine. An assembly of its own, for the door looks at assemblies.
using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityEngine
{
    public enum FindObjectsInactive
    {
        Exclude,
        Include,
    }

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
    }

    public class Object
    {
        bool gone;
        public string name { get; set; } = "";
        internal int secret = 5;

        internal int Hidden()
        {
            return secret;
        }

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

        public static Object FindFirstObjectByType(Type type, FindObjectsInactive inactive)
        {
            foreach (GameObject root in SceneManagement.SceneManager.Roots)
                if (root.activeSelf || inactive == FindObjectsInactive.Include)
                    foreach (Component c in root.All)
                        if (type.IsInstanceOfType(c))
                            return c;
            return null;
        }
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

    // Unity's calls who listens too late at once.
    public class AsyncOperation
    {
        Action<AsyncOperation> then;
        public bool isDone { get; private set; }
        public event Action<AsyncOperation> completed
        {
            add
            {
                if (isDone)
                    value(this);
                else
                    then += value;
            }
            remove { then -= value; }
        }

        public void End()
        {
            isDone = true;
            then?.Invoke(this);
        }
    }

    public class GameObject : Object
    {
        internal readonly List<Component> All = new List<Component>();
        public bool activeSelf { get; private set; } = true;

        public Transform transform { get; }

        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform { gameObject = this };
            All.Add(transform);
        }

        public Component GetComponent(Type type)
        {
            return All.Find(type.IsInstanceOfType);
        }

        public static GameObject Find(string path)
        {
            return SceneManagement.SceneManager.Kept.Find(x => x.name == path);
        }

        public T AddComponent<T>()
            where T : Component, new()
        {
            var c = new T { gameObject = this };
            All.Add(c);
            return c;
        }

        public void SetActive(bool on)
        {
            activeSelf = on;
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
        public static AsyncOperation Loading;

        public static AsyncOperation LoadSceneAsync(string name)
        {
            return Loading = new AsyncOperation();
        }

        public static Scene GetSceneAt(int i)
        {
            return new Scene { Roots = Roots.ToArray() };
        }
    }
}

namespace UnityEngine.Windows
{
    public static class File { }
}
