#if WASM_GUESTS
#nullable enable
using System;
using System.Reflection;
using UnityEngine;

namespace PocketWasm.Samples
{
    // The core has a type of this name too, for whoever compiles both into one assembly.
    using Type = System.Type;

    /// <summary>
    /// A plugin or script finds the classes of your game by their names, as "door", and uses their public members: what nobody thought of before the release. docs/open-door.md of the repository has the page.
    /// <para><b>Who has it can do what these classes can do. Give it to plugins of your own team, and take only signed ones.</b></para>
    /// </summary>
    [Guest("door")]
    public sealed partial class OpenDoor
    {
        readonly Assembly[] open;

        /// <param name="open">The assemblies of the game that are open. None: the one that this file is in.</param>
        public OpenDoor(params Assembly[] open)
        {
            this.open = open.Length > 0 ? open : new[] { typeof(OpenDoor).Assembly };
        }

        /// <summary>A class by its whole name, for its static members.</summary>
        [GuestCanFail]
        public Thing TypeOf(string name)
        {
            return new Thing(this, null, Named(name));
        }

        /// <summary>A component of this class in the scenes that are loaded, also one that is switched off. Any of them when there are more, null when there is none.</summary>
        [GuestCanFail]
        public Thing? Find(string component)
        {
            Type t = Named(component);
            if (!typeof(Component).IsAssignableFrom(t))
                throw new InvalidOperationException(t + " is no component");
            UnityEngine.Object found = UnityEngine.Object.FindFirstObjectByType(t, FindObjectsInactive.Include);
            return found == null ? null : new Thing(this, found, found.GetType());
        }

        Type Named(string name)
        {
            // Only a name goes on: il2cpp reads brackets in it too, for minutes when there are thousands.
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
            Type? other = null;
            if (isName)
                MoreNamed(name, ref other);
            if (other != null)
                return other;
            throw new InvalidOperationException("no class " + Short(name) + " of the game is open or in the app");
        }

        // Not the door itself: a guest would make it show what is behind it. member: of an object of the class of.
        internal bool IsOpen(Type t, Type? of = null, string member = "")
        {
            bool isOpen = Array.IndexOf(open, t.Assembly) >= 0;
            MoreOpen(t, of, member, ref isOpen);
            return isOpen && t != typeof(OpenDoor) && t != typeof(Thing);
        }

        // OpenDoorMore.cs, the large door, fills these and those of Thing. Without it the compiler leaves them out.
        partial void MoreNamed(string name, ref Type? found);

        partial void MoreOpen(Type t, Type? of, string member, ref bool isOpen);

        // A name comes from a file, and can be as long as one.
        internal static string Short(string name)
        {
            return name.Length > 100 ? name.Substring(0, 100) + ".." : name;
        }
    }

    /// <summary>What a guest gives and gets: one of the fields, or none for null. The name of an enum's value is a text.</summary>
    [Guest]
    public partial struct Value
    {
        public string? Text;
        public double? Number;
        public bool? Yes;
        public Thing? Object;
    }

    /// <summary>An object of the game, or a class.</summary>
    [Guest]
    public sealed partial class Thing
    {
        // What this file cannot do: a call that it finds nothing or too much for, and a value for a type.
        partial void More(string method, Value[] arguments, string name, ref bool isDone, ref Value result);

        static partial void MoreFits(Value a, Type t, ref object? v);

        const BindingFlags Own =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        const double Largest = 1L << 53; // up to here each whole number is a double
        readonly OpenDoor door;
        readonly object? target;
        readonly Type type;

        internal Thing(OpenDoor door, object? target, Type type)
        {
            this.door = door;
            this.target = target;
            this.type = type;
        }

        /// <summary>Reads a public field or property.</summary>
        [GuestCanFail]
        public Value Get(string member)
        {
            FieldInfo? f = Field(member);
            return f != null ? Give(door, f.GetValue(Alive(f.IsStatic))) : Run("get_" + member, new Value[0], member);
        }

        /// <summary>Sets a public field or property.</summary>
        [GuestCanFail]
        public void Set(string member, Value value)
        {
            if (target is ValueType)
                throw new InvalidOperationException("this " + type + " is a copy, and the game would not see it");
            FieldInfo? f = Field(member);
            if (f == null)
                Run("set_" + member, new[] { value }, member);
            // il2cpp would write a readonly one.
            else if (f.IsInitOnly || f.IsLiteral)
                throw new InvalidOperationException(OpenDoor.Short(member) + " is readonly");
            else
                f.SetValue(Alive(f.IsStatic), Take(value, f.FieldType, member));
        }

        /// <summary>Calls the public method with this name and as many arguments.</summary>
        [GuestCanFail]
        public Value Call(string method, Value[] arguments)
        {
            return Run(method, arguments, method);
        }

        FieldInfo? Field(string name)
        {
            for (Type? t = type; t != null; t = t.BaseType)
                if (door.IsOpen(t, type, name) && t.GetField(name, Own) is FieldInfo f)
                    return f;
            return null;
        }

        Value Run(string method, Value[] arguments, string name)
        {
            MethodInfo? found = null;
            Type? two = null;
            // The class itself first: what it overrides or hides in those below it does not count.
            for (Type? t = type; t != null && found == null; t = t.BaseType)
                if (door.IsOpen(t, type, method))
                    foreach (MethodInfo m in t.GetMethods(Own))
                        if (m.Name == method && m.GetParameters().Length == arguments.Length)
                        {
                            if (found != null)
                                two = t;
                            found = m;
                        }
            if (found == null || two != null || found.IsGenericMethod)
            {
                bool isDone = false;
                Value result = default;
                More(method, arguments, name, ref isDone, ref result);
                if (isDone)
                    return result;
                throw new InvalidOperationException(
                    two != null ? two + " has more than one " + method + " with as many arguments"
                    : found != null ? method + " is generic"
                    : type
                        + " has no public "
                        + OpenDoor.Short(name)
                        + (method == name ? " with " + arguments.Length + " arguments" : "")
                        + ", or Unity took it out of the app"
                );
            }
            // A Span lies on the stack, and il2cpp would keep its address.
            if (IsAddress(found.ReturnType))
                throw new InvalidOperationException(method + " gives an address");
            object? on = Alive(found.IsStatic);
            ParameterInfo[] parameters = found.GetParameters();
            var given = new object?[arguments.Length];
            for (int i = 0; i < given.Length; i++)
                given[i] = Take(
                    arguments[i],
                    parameters[i].ParameterType,
                    method == name ? "argument " + (i + 1) : name
                );
            return Give(door, Invoke(name, () => found.Invoke(on, given)));
        }

        // The game's own exception, and not the one that reflection puts around it.
        internal static object? Invoke(string name, Func<object?> call)
        {
            try
            {
                return call();
            }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                Exception inner = e.InnerException;
                throw new InvalidOperationException(name + ": " + inner.GetType().Name + ": " + inner.Message);
            }
        }

        internal static bool IsAddress(Type t)
        {
            return t.IsPointer
                || t.IsByRef
                || t.IsByRefLike
                || t.Namespace == "System" && t.Name.EndsWith("Span`1", StringComparison.Ordinal);
        }

        object? Alive(bool isStatic)
        {
            if (isStatic)
                return null;
            if (target == null)
                throw new InvalidOperationException("this needs an object, and " + type + " is the class");
            if (target is UnityEngine.Object o && o == null)
                throw new InvalidOperationException("the game has destroyed this " + type);
            return target;
        }

        static object? Take(Value a, Type t, string name)
        {
            return Fits(a, t, out object? v)
                ? v
                : throw new InvalidOperationException(OpenDoor.Short(name) + " has to be a " + t);
        }

        internal static bool Fits(Value a, Type t, out object? v)
        {
            Type inner = Nullable.GetUnderlyingType(t) ?? t;
            v = null;
            MoreFits(a, inner, ref v);
            v ??=
                a.Object?.target != null ? a.Object.Alive(false)
                : a.Text != null && inner.IsEnum ? Named(inner, a.Text)
                : a.Text != null ? a.Text
                : a.Yes != null ? a.Yes.Value
                : a.Number != null ? Number(a.Number.Value, inner)
                : null;
            // Nothing is null, and what does not fit is neither.
            bool isNothing = a.Object == null && a.Text == null && a.Yes == null && a.Number == null;
            return !t.IsByRef && (isNothing ? !t.IsValueType || inner != t : inner.IsInstanceOfType(v));
        }

        static object? Named(Type t, string name)
        {
            int i = Array.IndexOf(Enum.GetNames(t), name);
            return i < 0 ? null : Enum.GetValues(t).GetValue(i);
        }

        // Null when it does not fit. Not with checked, which looks only for too large in il2cpp, and not with Convert, which brings the calendars of .NET into the app.
        static object? Number(double d, Type t)
        {
            if (t == typeof(double) || t == typeof(object))
                return d;
            if (t == typeof(float))
                return Math.Abs(d) <= float.MaxValue || double.IsNaN(d) || double.IsInfinity(d)
                    ? (float)d
                    : (object?)null;
            if (!(Math.Abs(d) <= Largest) || d != Math.Floor(d))
                return null;
            long n = (long)d;
            return t == typeof(int) && n == (int)n ? (int)n
                : t == typeof(long) ? n
                : t == typeof(uint) && n == (uint)n ? (uint)n
                : t == typeof(short) && n == (short)n ? (short)n
                : t == typeof(byte) && n == (byte)n ? (byte)n
                : (object?)null;
        }

        internal static Value Give(OpenDoor door, object? v)
        {
            switch (v)
            {
                case null:
                case UnityEngine.Object o when o == null:
                    return default;
                case string s:
                    return new Value { Text = s };
                case bool b:
                    return new Value { Yes = b };
                case int n:
                    return new Value { Number = n };
                case long n when n >= -(1L << 53) && n <= 1L << 53:
                    return new Value { Number = n };
                case uint n:
                    return new Value { Number = n };
                case short n:
                    return new Value { Number = n };
                case byte n:
                    return new Value { Number = n };
                case float n:
                    return new Value { Number = n };
                case double n:
                    return new Value { Number = n };
                case Enum _:
                    return new Value { Text = Enum.GetName(v.GetType(), v) ?? throw No(v) };
            }
            if (v.GetType().IsPrimitive || v is decimal)
                throw No(v);
            return new Value { Object = new Thing(door, v, v.GetType()) };
        }

        static Exception No(object v)
        {
            return new InvalidOperationException(
                "the game gave a " + v.GetType() + " that is no number, text or name for a guest"
            );
        }
    }
}
#endif
