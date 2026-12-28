// What the door and the game of the test use of UnityEngine. An assembly of its own, for the door looks at assemblies.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public enum FindObjectsInactive
    {
        Exclude,
        Include,
    }

    public class Object
    {
        bool gone;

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
    }

    public class MonoBehaviour : Component { }

    public class GameObject : Object
    {
        internal readonly List<Component> All = new List<Component>();
        public bool activeSelf { get; private set; } = true;

        public GameObject(string name) { }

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
        public static string version => "3.0";
    }
}

namespace UnityEngine.SceneManagement
{
    public static class SceneManager
    {
        public static readonly List<GameObject> Roots = new List<GameObject>();
    }
}
