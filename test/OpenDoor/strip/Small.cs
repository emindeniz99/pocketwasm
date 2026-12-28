// The least door, only to weigh it: DOOR=.../Small.cs ../strip.sh size. The game's own classes, public members, the first method with this number of arguments. Nobody has tried to break it.
#if WASM_GUESTS
#nullable enable
using System;
using System.Reflection;
using UnityEngine;

namespace WasmCore.Samples
{
    [Guest("door")]
    public sealed partial class OpenDoor
    {
        readonly Assembly[] open;

        // The game's own assemblies.
        public OpenDoor(params Assembly[] open)
        {
            this.open = open.Length > 0 ? open : new[] { typeof(OpenDoor).Assembly };
        }

        [GuestCanFail]
        public Thing TypeOf(string name)
        {
            return new Thing(this, null, Find(name));
        }

        // The first component of this class, also one that is switched off.
        [GuestCanFail]
        public Thing? Find(string name, bool inScene)
        {
            foreach (UnityEngine.Object one in Resources.FindObjectsOfTypeAll(Find(name)))
                if (one != null)
                    return new Thing(this, one, one.GetType());
            return null;
        }

        Type Find(string name)
        {
            bool isName = name.Length > 0 && name.Length <= 300;
            foreach (char c in name)
                isName &= char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '+';
            if (isName)
                foreach (Assembly one in open)
                {
                    Type? t = one.GetType(name, false);
                    if (t != null && IsOpen(t))
                        return t;
                }
            throw new InvalidOperationException("no class of this name is open");
        }

        internal bool IsOpen(Type? t)
        {
            return t != null && Array.IndexOf(open, t.Assembly) >= 0 && t != typeof(OpenDoor) && t != typeof(Thing);
        }
    }

    [Guest]
    public partial struct Argument
    {
        public string? Text;
        public double? Number;
        public bool? Yes;
        public Thing? Object;
    }

    [Guest]
    public partial struct Value
    {
        public string? Text;
        public double? Number;
        public bool? Yes;
        public Thing? Object;
    }

    [Guest]
    public sealed partial class Thing
    {
        const BindingFlags Public =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
        readonly OpenDoor door;
        readonly object? target;
        readonly Type type;

        internal Thing(OpenDoor door, object? target, Type type)
        {
            this.door = door;
            this.target = target;
            this.type = type;
        }

        [GuestCanFail]
        public Value Get(string member)
        {
            FieldInfo? f = type.GetField(member, Public);
            return f != null && door.IsOpen(f.DeclaringType)
                ? Give(f.GetValue(Alive(f.IsStatic)))
                : Call("get_" + member, new Argument[0]);
        }

        [GuestCanFail]
        public void Set(string member, Argument value)
        {
            FieldInfo? f = type.GetField(member, Public);
            if (f == null || !door.IsOpen(f.DeclaringType) || f.IsInitOnly || f.IsLiteral)
                Call("set_" + member, new[] { value });
            else
                f.SetValue(Alive(f.IsStatic), Take(value, f.FieldType));
        }

        [GuestCanFail]
        public Value Call(string method, Argument[] arguments)
        {
            foreach (MethodInfo m in type.GetMethods(Public))
            {
                ParameterInfo[] all = m.GetParameters();
                if (
                    m.Name != method
                    || all.Length != arguments.Length
                    || m.IsGenericMethod
                    || !door.IsOpen(m.DeclaringType)
                )
                    continue;
                var given = new object?[all.Length];
                for (int i = 0; i < given.Length; i++)
                    given[i] = Take(arguments[i], all[i].ParameterType);
                return Give(m.Invoke(Alive(m.IsStatic), given));
            }
            throw new InvalidOperationException(type + " has no such public member");
        }

        object? Alive(bool isStatic)
        {
            return isStatic ? null
                : target == null || target is UnityEngine.Object o && o == null
                    ? throw new InvalidOperationException("there is no " + type)
                : target;
        }

        static object? Take(Argument a, Type t)
        {
            object? v =
                a.Object != null ? a.Object.target
                : a.Text != null
                    ? t.IsEnum ? Enum.Parse(t, a.Text)
                        : a.Text
                : a.Yes != null ? a.Yes.Value
                : a.Number == null ? null
                : t == typeof(int) && a.Number == (int)a.Number.Value ? (int)a.Number.Value
                : t == typeof(long) ? (long)a.Number.Value
                : t == typeof(float) ? (float)a.Number.Value
                : (object)a.Number.Value;
            return v == null && !t.IsValueType || t.IsInstanceOfType(v)
                ? v
                : throw new InvalidOperationException("this is a " + t);
        }

        Value Give(object? v)
        {
            return v switch
            {
                null => default,
                string s => new Value { Text = s },
                bool b => new Value { Yes = b },
                Enum _ => new Value { Text = v.ToString() },
                int n => new Value { Number = n },
                long n => new Value { Number = n },
                float n => new Value { Number = n },
                double n => new Value { Number = n },
                _ => new Value { Object = new Thing(door, v, v.GetType()) },
            };
        }
    }
}
#endif
