#if WASM_GUESTS
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WasmCore.Samples
{
    // The core has types of these names too, for whoever compiles both into one assembly.
    using Task = System.Threading.Tasks.Task;
    using Type = System.Type;

    /// <summary>
    /// Opens your whole game to a plugin or a script, as "door": any class by its name, any member of it, and the objects of the scene. What nobody thought of on the day of the release can be called later without a new app.
    /// <para><b>Give it to your own plugins only, and take only signed ones.</b> Who has the door can do what your game can do: give goods, buy, send requests that your classes send. For plugins of others write a class with [Guest] that has a few functions.</para>
    /// <para>It is a file to copy, with no tick: a game without it has no such door. link.xml beside it keeps the parts of UnityEngine that a plugin will want.</para>
    /// </summary>
    [Guest("door")]
    public sealed partial class OpenDoor
    {
        /// <summary>
        /// What is open when you name nothing. A line is an assembly, and behind it the namespaces that are open in it, there with public members only. An assembly alone is one of yours: all types, private members too.
        /// <para>Not in it, on purpose: System with files, processes, threads and reflection, the network, AndroidJavaObject, the parts of Unity that take addresses of memory.</para>
        /// </summary>
        [GuestHidden]
        public static string[] Usual()
        {
            return new[]
            {
                "Assembly-CSharp",
                "Assembly-CSharp-firstpass",
                "UnityEngine.CoreModule UnityEngine UnityEngine.SceneManagement UnityEngine.Events",
                "UnityEngine.UIModule UnityEngine",
                "UnityEngine.UI UnityEngine.UI UnityEngine.EventSystems",
                "Unity.TextMeshPro TMPro",
                "Unity.ugui TMPro",
                "UnityEngine.AnimationModule UnityEngine",
                "UnityEngine.AudioModule UnityEngine",
                "UnityEngine.ParticleSystemModule UnityEngine",
                "UnityEngine.TextRenderingModule UnityEngine",
            };
        }

        /// <summary>Closed though its assembly is open: a type, or a member of one. Yours to add to, such as "Wallet" or "Player.Token". It holds for the classes below such a type too, as far as the type itself made the member.</summary>
        [GuestHidden]
        public readonly HashSet<string> Closed = new HashSet<string>
        {
            "UnityEngine.Security",
            "UnityEngine.Application.OpenURL",
            "UnityEngine.Application.Quit",
            "UnityEngine.Application.Unload",
        };

        /// <summary>Coroutines that a guest waits for run on this one. Without it the door makes an object for them.</summary>
        [GuestHidden]
        public MonoBehaviour? Runner;

        // Of each assembly the namespaces, or null for all.
        readonly Dictionary<Assembly, string[]?> open = new Dictionary<Assembly, string[]?>();
        readonly Dictionary<Type, Dictionary<string, List<MemberInfo>>> members =
            new Dictionary<Type, Dictionary<string, List<MemberInfo>>>();

        // One Thing for each object, so that the same object has the same number for a guest. It holds nobody back from the garbage collector.
        readonly ConditionalWeakTable<object, Thing> things = new ConditionalWeakTable<object, Thing>();

        readonly Dictionary<Type, Thing> types = new Dictionary<Type, Thing>();

        /// <param name="lines">As in <see cref="Usual"/>, which is what an empty list means.</param>
        public OpenDoor(params string[] lines)
        {
            foreach (string line in lines.Length == 0 ? Usual() : lines)
            {
                string[] words = line.Split(' ');
                try
                {
                    open[Assembly.Load(words[0])] = words.Length == 1 ? null : words;
                }
                // A game without this package, or whose app does not use it.
                catch (System.IO.IOException) { }
            }
        }

        // ---- What a guest calls

        /// <summary>A class by its whole name, with its static members: "Inventory", "UnityEngine.Time".</summary>
        [GuestCanFail]
        public Thing TypeOf(string name)
        {
            Type t = Find(name);
            if (!types.TryGetValue(t, out Thing? thing))
                types[t] = thing = new Thing(this, null, t);
            return thing;
        }

        /// <summary>An object of the scenes that are loaded, also one that is switched off: "Canvas/Shop/Price". With a type it is that component of it, and with an empty path the first one anywhere. Null: there is none.</summary>
        [GuestCanFail]
        public Thing? Find(string path, string? component = null)
        {
            Type? type = component == null ? null : Find(component);
            int slash = path.IndexOf('/');
            string first = slash < 0 ? path : path.Substring(0, slash);
            UnityEngine.Object? found = null;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                foreach (GameObject root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                {
                    if (path.Length == 0 && type != null)
                        found = root.GetComponentInChildren(type, true);
                    else if (root.name == first)
                        found = At(slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1)), type);
                    if (found != null)
                        return Of(found);
                }
            // Those of DontDestroyOnLoad stand in no scene, and Unity finds them when they are switched on.
            GameObject there = path.Length == 0 ? null! : GameObject.Find(path);
            return there == null ? null : Of(At(there.transform, type));
        }

        static UnityEngine.Object? At(Transform t, Type? type)
        {
            return t == null ? null
                : type == null ? t.gameObject
                : t.GetComponent(type);
        }

        /// <summary>A new object of a class or struct: "UnityEngine.Vector3" with three numbers.</summary>
        [GuestCanFail]
        public Thing Make(string type, Argument[] arguments)
        {
            Type t = Find(type);
            ConstructorInfo[] all = t.GetConstructors(IsOwn(t) ? Every : Every & ~BindingFlags.NonPublic);
            object? made = t.IsAbstract ? null : Run(t, "constructor", all, null, arguments, out object?[] _);
            // A struct has one more, which reflection does not name.
            if (made == null && !t.IsAbstract && t.IsValueType && arguments.Length == 0)
                made = Activator.CreateInstance(t);
            return Of(made ?? throw new DoorException(t + " cannot be made"))!;
        }

        /// <summary>A new array. The type is that of the entries: "string", "int", "float", "double", "bool", "object", or a class.</summary>
        [GuestCanFail]
        public Thing MakeArray(string type, Argument[] items)
        {
            Type t =
                type == "string" ? typeof(string)
                : type == "int" ? typeof(int)
                : type == "float" ? typeof(float)
                : type == "double" ? typeof(double)
                : type == "bool" ? typeof(bool)
                : type == "object" ? typeof(object)
                : Find(type);
            if (IsAddress(t))
                throw new DoorException("no array of " + t);
            var array = Array.CreateInstance(t, items.Length);
            for (int i = 0; i < items.Length; i++)
                array.SetValue(Need(items[i], t, "item " + i), i);
            return Of(array)!;
        }

        /// <summary>Something to give where the game wants a function, such as an Action, or for the add_ of an event. Each call of it is one answer for Wait.</summary>
        public Thing Callback()
        {
            return Of(new Signal(this))!;
        }

        // ---- What is open

        Type Find(string name)
        {
            // Only a name goes on: with brackets, commas and stars IL2CPP reads a type out of the text, and for a long one that takes minutes.
            bool isName = name.Length > 0 && name.Length <= 300;
            foreach (char c in name)
                isName &= char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '+';
            if (isName)
                foreach (Assembly one in open.Keys)
                {
                    Type? t = one.GetType(name, false);
                    if (t != null && IsOpen(t))
                        return t;
                }
            throw new DoorException(
                "no class "
                    + Short(name)
                    + " is open. It needs its whole name, and an app keeps only what link.xml names or its own code uses"
            );
        }

        internal bool IsOpen(Type t)
        {
            if (IsAddress(t) || t.IsGenericParameter || t.IsArray)
                return false;
            // Lists and dictionaries, whatever is in them.
            if (t.IsGenericType && t.Namespace == "System.Collections.Generic")
                return true;
            if (!open.TryGetValue(t.Assembly, out string[]? names))
                return false;
            // The door itself never: a guest would make one that opens System too.
            for (Type? outer = t; outer != null; outer = outer.DeclaringType)
                if (
                    Closed.Contains(NameOf(outer))
                    || names != null && !(outer.IsPublic || outer.IsNestedPublic)
                    || outer == typeof(OpenDoor)
                    || outer == typeof(Thing)
                    || outer == typeof(Signal)
                )
                    return false;
            return names == null || Array.IndexOf(names, t.Namespace ?? "", 1) > 0;
        }

        bool IsOwn(Type t)
        {
            return open.TryGetValue(t.Assembly, out string[]? names) && names == null;
        }

        // Of a generic type the name before the `.
        static string NameOf(Type t)
        {
            string name = (t.IsGenericType ? t.GetGenericTypeDefinition() : t).FullName ?? t.Name;
            int end = name.IndexOf('`');
            return end < 0 ? name : name.Substring(0, end);
        }

        // An address of memory, or a type that may stand only on the stack: il2cpp would put it into a box.
        internal static bool IsAddress(Type t)
        {
            return t.IsPointer
                || t.IsByRef
                || t == typeof(void)
                || t == typeof(IntPtr)
                || t == typeof(UIntPtr)
                || t.IsByRefLike
                // il2cpp says no for these two.
                || t.IsValueType
                    && t.Namespace == "System"
                    && (NameOf(t) == "System.Span" || NameOf(t) == "System.ReadOnlySpan");
        }

        const BindingFlags Every =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        // All members of a type and of those below it, the nearest first. Kept, so a name that is wrong costs no search.
        internal List<MemberInfo>? Members(Type t, string name)
        {
            if (!members.TryGetValue(t, out Dictionary<string, List<MemberInfo>>? all))
            {
                all = new Dictionary<string, List<MemberInfo>>();
                for (Type? one = t; one != null; one = one.BaseType)
                    if (IsOpen(one))
                        foreach (
                            MemberInfo m in one.GetMembers(
                                BindingFlags.Static | (IsOwn(one) ? Every : Every & ~BindingFlags.NonPublic)
                            )
                        )
                        {
                            if (Closed.Contains(NameOf(one) + "." + PlainName(m)))
                                continue;
                            if (!all.TryGetValue(m.Name, out List<MemberInfo>? same))
                                all[m.Name] = same = new List<MemberInfo>();
                            same.Add(m);
                        }
                members[t] = all;
            }
            return all.TryGetValue(name, out List<MemberInfo>? found) ? found : null;
        }

        // get_Token and <Token>k__BackingField belong to Token.
        static string PlainName(MemberInfo m)
        {
            string name = m.Name;
            if (name[0] == '<')
                return name.Substring(1, name.IndexOf('>') - 1);
            return m is MethodInfo method && method.IsSpecialName && name.IndexOf('_') is int i && i > 0
                ? name.Substring(i + 1)
                : name;
        }

        // ---- Calls

        // Runs the one that fits the arguments best. all: what stood behind ref and out, in their order.
        internal object? Run(
            Type t,
            string name,
            IEnumerable<MemberInfo>? candidates,
            object? target,
            Argument[] arguments,
            out object?[] outs
        )
        {
            MethodBase? best = null;
            object?[]? given = null;
            int least = int.MaxValue;
            string why = "";
            foreach (MemberInfo m in candidates ?? new MemberInfo[0])
                if (m is MethodBase method && (method.IsStatic || target != null || method.IsConstructor))
                {
                    object?[]? values = Fit(method, arguments, out int cost, ref why);
                    if (values != null && cost < least)
                    {
                        best = method;
                        given = values;
                        least = cost;
                    }
                }
            outs = new object?[0];
            if (best == null)
            {
                if (name == "constructor" && t.IsValueType && arguments.Length == 0)
                    return null;
                throw new DoorException(
                    t
                        + " has no "
                        + Short(name)
                        + " that is open"
                        + (target == null && name != "constructor" ? " and static" : "")
                        + (why == "" ? "" : " and takes these arguments: " + why)
                );
            }
            object? result = Run(() => best is ConstructorInfo c ? c.Invoke(given) : best.Invoke(target, given));
            ParameterInfo[] parameters = best.GetParameters();
            var list = new List<object?>();
            for (int i = 0; i < parameters.Length; i++)
                if (parameters[i].ParameterType.IsByRef)
                    list.Add(given![i]);
            outs = list.ToArray();
            return result;
        }

        // The game's own exception, and not the one that reflection puts around it.
        internal static object? Run(Func<object?> work)
        {
            try
            {
                return work();
            }
            catch (Exception e) when (!(e is DoorException))
            {
                Exception inner = (e as TargetInvocationException)?.InnerException ?? e;
                throw new DoorException(inner.GetType().Name + ": " + inner.Message);
            }
        }

        object?[]? Fit(MethodBase m, Argument[] arguments, out int cost, ref string why)
        {
            cost = 0;
            if (m.ContainsGenericParameters)
            {
                why = "it is generic";
                return null;
            }
            Type result = m is MethodInfo method ? method.ReturnType : typeof(object);
            ParameterInfo[] parameters = m.GetParameters();
            var values = new object?[parameters.Length];
            int used = 0;
            if (result != typeof(void) && IsAddress(result))
            {
                why = "it gives a " + result.Name;
                return null;
            }
            for (int i = 0; i < parameters.Length; i++)
            {
                ParameterInfo p = parameters[i];
                Type t = p.ParameterType.IsByRef ? p.ParameterType.GetElementType()! : p.ParameterType;
                if (IsAddress(t))
                {
                    why = p.Name + " is a " + t.Name;
                    return null;
                }
                // The method fills it.
                if (p.ParameterType.IsByRef && p.IsOut && !p.IsIn)
                    continue;
                if (used == arguments.Length)
                {
                    if (!p.IsOptional)
                    {
                        why = p.Name + " is missing";
                        return null;
                    }
                    values[i] = p.HasDefaultValue ? p.DefaultValue : null;
                    cost++;
                    continue;
                }
                int one = Fit(arguments[used++], t, out values[i]);
                if (one < 0)
                {
                    why = p.Name + " is a " + t;
                    return null;
                }
                cost += one;
            }
            if (used == arguments.Length)
                return values;
            why = "it takes " + used;
            return null;
        }

        internal object? Need(Argument a, Type t, string what)
        {
            if (IsAddress(t) || Fit(a, t, out object? value) < 0)
                throw new DoorException(what + " is a " + t);
            return value;
        }

        // The argument as a value of this type, and how far it is from it: 0 is the same, below 0 it does not fit.
        static int Fit(Argument a, Type t, out object? value)
        {
            value = null;
            Type inner = Nullable.GetUnderlyingType(t) ?? t;
            if (a.Object != null)
            {
                object? o = a.Object.Target;
                if (o == null)
                    value = a.Object.Type;
                else if (o is Signal signal && typeof(Delegate).IsAssignableFrom(t))
                    value = signal.As(t);
                else
                    value = o;
                // A class itself goes where a Type is wanted, and nowhere else.
                bool fits = o == null ? t == typeof(Type) : value != null && inner.IsInstanceOfType(value);
                return !fits ? -1
                    : value!.GetType() == inner ? 0
                    : inner == typeof(object) ? 3
                    : 1;
            }
            if (a.Text != null)
            {
                value = a.Text;
                if (inner == typeof(string))
                    return 0;
                if (inner == typeof(object))
                    return 4;
                if (inner == typeof(char) && a.Text.Length == 1)
                    value = a.Text[0];
                else if (!inner.IsEnum || !Names(a.Text, inner, out value))
                    return -1;
                return 1;
            }
            if (a.Yes != null)
            {
                value = a.Yes.Value;
                return inner == typeof(bool) ? 0
                    : inner == typeof(object) ? 4
                    : -1;
            }
            if (a.Whole != null || a.Number != null)
                return Fit(a.Whole, a.Number ?? a.Whole!.Value, inner, out value);
            return t.IsValueType && inner == t ? -1 : 1;
        }

        // Names of an enum: "Rare", or "Left, Right" for one with flags. No number, for that would be a value without a name.
        static bool Names(string text, Type t, out object? value)
        {
            value = null;
            string[] all = Enum.GetNames(t);
            string[] some = text.Split(',');
            foreach (string one in some)
                if (some.Length > all.Length || Array.IndexOf(all, one.Trim()) < 0)
                    return false;
            value = Enum.Parse(t, text);
            return true;
        }

        static int Fit(long? whole, double number, Type t, out object? value)
        {
            value = null;
            // 3.0 of a script is 3.
            if (whole == null && number == Math.Floor(number) && Math.Abs(number) < 1L << 53)
                whole = (long)number;
            switch (t.IsEnum ? TypeCode.Empty : Type.GetTypeCode(t))
            {
                case TypeCode.Single:
                    value = (float)number;
                    return 3;
                case TypeCode.Double:
                    value = number;
                    return whole == null ? 0 : 2;
                case TypeCode.Decimal:
                    if (whole != null)
                        value = (decimal)whole.Value;
                    else if (Math.Abs(number) < 1e28)
                        value = (decimal)number;
                    return value == null ? -1 : 3;
                case TypeCode.Object when t == typeof(object):
                    value =
                        whole == null ? number
                        : whole >= int.MinValue && whole <= int.MaxValue ? (int)whole.Value
                        : (object)whole.Value;
                    return 4;
                case TypeCode.SByte:
                case TypeCode.Byte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                    if (whole == null)
                        return -1;
                    try
                    {
                        // Not a cast in checked: il2cpp makes 4294967295 of -1 there.
                        value = Convert.ChangeType(whole.Value, t);
                    }
                    catch (OverflowException)
                    {
                        return -1;
                    }
                    return t == typeof(int) ? 0 : 1;
                default:
                    return -1;
            }
        }

        // ---- Values for the guest

        internal Value Give(object? o)
        {
            switch (o)
            {
                case null:
                    return default;
                case string text:
                    return new Value { Text = text };
                case bool yes:
                    return new Value { Yes = yes };
                case char _:
                case Enum _:
                    return new Value { Text = o.ToString() };
                case float n:
                    return new Value { Number = n };
                case double n:
                    return new Value { Number = n };
                case decimal n:
                    return new Value { Number = (double)n };
                case ulong n when n > long.MaxValue:
                    return new Value { Number = n };
                case ulong n:
                    return new Value { Whole = (long)n };
                case long n:
                    return new Value { Whole = n };
                case int n:
                    return new Value { Whole = n };
                case uint n:
                    return new Value { Whole = n };
                case short n:
                    return new Value { Whole = n };
                case ushort n:
                    return new Value { Whole = n };
                case sbyte n:
                    return new Value { Whole = n };
                case byte n:
                    return new Value { Whole = n };
                default:
                    return new Value { Object = Of(o) };
            }
        }

        // Null for one that Unity destroyed.
        internal Thing? Of(object? o)
        {
            if (o == null || o is UnityEngine.Object unity && unity == null)
                return null;
            // A struct in a box is a copy of its own each time.
            return o is ValueType
                ? new Thing(this, o, o.GetType())
                : things.GetValue(o, x => new Thing(this, x, x.GetType()));
        }

        // A name comes from a file and can be as long as the file.
        internal static string Short(string name)
        {
            return name.Length > 100 ? name.Substring(0, 100) + ".." : name;
        }

        internal static async Task<Value> Wait(OpenDoor door, Task task)
        {
            try
            {
                await task;
            }
            catch (Exception e)
            {
                throw new DoorException(e.GetType().Name + ": " + e.Message);
            }
            // This line keeps Result in the app, and the next one finds it by its name.
            if (task is Task<object?> any)
                return door.Give(any.Result);
            PropertyInfo? result = null;
            for (Type? t = task.GetType(); t != null && result == null; t = t.BaseType)
                if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Task<>))
                    result = t.GetProperty("Result");
            // A Task without a value has one inside that nobody shall see.
            return result == null || result.PropertyType.Name == "VoidTaskResult"
                ? default
                : door.Give(result.GetValue(task));
        }

        internal Task<Value> Wait(IEnumerator routine)
        {
            if (Runner == null)
            {
                var home = new GameObject("OpenDoor");
                UnityEngine.Object.DontDestroyOnLoad(home);
                Runner = home.AddComponent<DoorRunner>();
            }
            var end = new TaskCompletionSource<Value>();
            Runner.StartCoroutine(Steps(routine, end));
            return end.Task;
        }

        // Unity writes an exception of a coroutine into the Console and says nothing to whoever waits.
        static IEnumerator Steps(IEnumerator routine, TaskCompletionSource<Value> end)
        {
            for (; ; )
            {
                try
                {
                    if (!routine.MoveNext())
                        break;
                }
                catch (Exception e)
                {
                    end.SetException(new DoorException(e.GetType().Name + ": " + e.Message));
                    yield break;
                }
                yield return routine.Current;
            }
            end.SetResult(default);
        }
    }

    /// <summary>What the door says no to, and what the game threw behind it. A script gets an error with these words, a compiled plugin a result.</summary>
    public sealed class DoorException : Exception
    {
        public DoorException(string message)
            : base(message) { }
    }

    /// <summary>What a guest gives: one of the fields, or none for null.</summary>
    [Guest]
    public partial struct Argument
    {
        public string? Text;
        public long? Whole;
        public double? Number;
        public bool? Yes;
        public Thing? Object;
    }

    /// <summary>What a guest gets: one of the fields, or none for null. The name of an enum's value is a text.</summary>
    [Guest]
    public partial struct Value
    {
        public string? Text;
        public long? Whole;
        public double? Number;
        public bool? Yes;
        public Thing? Object;
    }

    /// <summary>An object of the game, or a class with its static members.</summary>
    [Guest]
    public sealed partial class Thing
    {
        readonly OpenDoor door;
        internal readonly object? Target;
        internal readonly Type Type;

        internal Thing(OpenDoor door, object? target, Type type)
        {
            this.door = door;
            Target = target;
            Type = type;
        }

        /// <summary>The whole name of its class.</summary>
        public string TypeName => Type.ToString();

        /// <summary>"method", "value" for a field or property, or an empty text for what is not there or not open.</summary>
        public string What(string member)
        {
            foreach (MemberInfo m in door.Members(Type, member) ?? new List<MemberInfo>())
                if (m is MethodInfo)
                    return "method";
                else if (m is FieldInfo || m is PropertyInfo)
                    return "value";
            return "";
        }

        /// <summary>Reads a field or a property.</summary>
        [GuestCanFail]
        public Value Get(string member)
        {
            object? target = Alive();
            MemberInfo m = Field(member);
            if (m is PropertyInfo { CanRead: false })
                throw new DoorException(OpenDoor.Short(member) + " can only be set");
            if (OpenDoor.IsAddress(m is FieldInfo f ? f.FieldType : ((PropertyInfo)m).PropertyType))
                throw new DoorException(OpenDoor.Short(member) + " is an address");
            return door.Give(
                OpenDoor.Run(() =>
                    m is FieldInfo field ? field.GetValue(target) : ((PropertyInfo)m).GetValue(target, null)
                )
            );
        }

        /// <summary>Sets a field or a property. A struct that Get gave is a copy: change it, then set it.</summary>
        [GuestCanFail]
        public void Set(string member, Argument value)
        {
            object? target = Alive();
            MemberInfo m = Field(member);
            if (m is FieldInfo field)
            {
                // il2cpp would write a readonly one.
                if (field.IsInitOnly || field.IsLiteral)
                    throw new DoorException(OpenDoor.Short(member) + " is readonly");
                field.SetValue(target, door.Need(value, field.FieldType, OpenDoor.Short(member)));
                return;
            }
            var property = (PropertyInfo)m;
            if (!property.CanWrite)
                throw new DoorException(OpenDoor.Short(member) + " is readonly");
            object? to = door.Need(value, property.PropertyType, OpenDoor.Short(member));
            OpenDoor.Run(() =>
            {
                property.SetValue(target, to, null);
                return null;
            });
        }

        MemberInfo Field(string name)
        {
            foreach (MemberInfo m in door.Members(Type, name) ?? new List<MemberInfo>())
                if (
                    m is FieldInfo field && (field.IsStatic || Target != null)
                    || m is PropertyInfo p
                        && p.GetIndexParameters().Length == 0
                        && (Target != null || (p.GetGetMethod(true) ?? p.GetSetMethod(true))?.IsStatic == true)
                )
                    return m;
            throw new DoorException(
                Type + " has no field or property " + OpenDoor.Short(name) + " that is open" + Static()
            );
        }

        string Static()
        {
            return Target == null ? " and static" : "";
        }

        /// <summary>Calls a method. Of several with one name it is the one that fits best, and arguments with a default can be left out.</summary>
        [GuestCanFail]
        public Value Call(string method, Argument[] arguments)
        {
            return door.Give(door.Run(Type, method, door.Members(Type, method), Alive(), arguments, out object?[] _));
        }

        /// <summary>The same for a method with ref or out: the result, and behind it what these have then. An out takes no argument.</summary>
        [GuestCanFail]
        public Value[] CallAll(string method, Argument[] arguments)
        {
            object? result = door.Run(Type, method, door.Members(Type, method), Alive(), arguments, out object?[] outs);
            var all = new Value[outs.Length + 1];
            all[0] = door.Give(result);
            for (int i = 0; i < outs.Length; i++)
                all[i + 1] = door.Give(outs[i]);
            return all;
        }

        /// <summary>What is in an array, a list or anything else that foreach takes, up to most. Of a dictionary each key, and its value behind it.</summary>
        [GuestCanFail]
        public Value[] Items(int most = 1000)
        {
            object? target = Alive();
            // Some lists have no end.
            most = Math.Min(most, 10000);
            var all = new List<Value>();
            OpenDoor.Run(() =>
            {
                if (target is IDictionary map)
                    for (IDictionaryEnumerator e = map.GetEnumerator(); all.Count + 1 < most && e.MoveNext(); )
                    {
                        all.Add(door.Give(e.Key));
                        all.Add(door.Give(e.Value));
                    }
                else
                    foreach (object? one in target as IEnumerable ?? throw new DoorException(Type + " has no items"))
                    {
                        if (all.Count >= most)
                            break;
                        all.Add(door.Give(one));
                    }
                return null;
            });
            return all.ToArray();
        }

        /// <summary>Puts a value into an array or a list.</summary>
        [GuestCanFail]
        public void SetItem(int index, Argument value)
        {
            IList list = Alive() as IList ?? throw new DoorException(Type + " has no places");
            Type t =
                Type.IsArray ? Type.GetElementType()!
                : Type.IsGenericType ? Type.GetGenericArguments()[0]
                : typeof(object);
            object? to = door.Need(value, t, "item " + index);
            OpenDoor.Run(() =>
            {
                list[index] = to;
                return null;
            });
        }

        /// <summary>Waits for a Task, for a coroutine that the game has not started, or for the next call of a callback.</summary>
        [GuestCanFail]
        public Task<Value> Wait()
        {
            object? target = Alive();
            return target is Task task ? OpenDoor.Wait(door, task)
                : target is Signal signal ? signal.Next()
                : target is IEnumerator routine ? door.Wait(routine)
                : throw new DoorException(Type + " is nothing to wait for");
        }

        object? Alive()
        {
            if (Target is UnityEngine.Object unity && unity == null)
                throw new DoorException("the game has destroyed this " + Type.Name);
            return Target;
        }
    }

    // Stands where the game wants a function without a result.
    sealed class Signal
    {
        const int Most = 1000;
        readonly OpenDoor door;
        readonly Queue<Value> came = new Queue<Value>();
        readonly Queue<TaskCompletionSource<Value>> waits = new Queue<TaskCompletionSource<Value>>();

        public Signal(OpenDoor door)
        {
            this.door = door;
        }

        // Null when the type wants something else. The arguments have to be exactly those of the type: il2cpp does not look, and would take a number for an address.
        public Delegate? As(Type t)
        {
            MethodInfo? invoke = t.IsAbstract || t.ContainsGenericParameters ? null : t.GetMethod("Invoke");
            if (invoke == null || invoke.ReturnType != typeof(void))
                return null;
            ParameterInfo[] parameters = invoke.GetParameters();
            var types = new Type[parameters.Length];
            for (int i = 0; i < types.Length; i++)
            {
                types[i] = parameters[i].ParameterType;
                if (OpenDoor.IsAddress(types[i]))
                    return null;
            }
            if (types.Length == 0)
                return Delegate.CreateDelegate(t, this, new Action(Came).Method);
            if (types.Length > 2)
                return null;
            // The code for texts is that for all classes, and names the two methods for the linker.
            MethodInfo came =
                types.Length == 1 ? new Action<string>(Came).Method : new Action<string, string>(Came).Method;
            return Delegate.CreateDelegate(t, this, came.GetGenericMethodDefinition().MakeGenericMethod(types));
        }

        void Came()
        {
            Add(default);
        }

        void Came<T>(T one)
        {
            Add(door.Give(one));
        }

        // Two arguments are an array.
        void Came<T, U>(T one, U two)
        {
            Add(door.Give(new object?[] { one, two }));
        }

        void Add(Value v)
        {
            if (waits.Count > 0)
                waits.Dequeue().SetResult(v);
            // Nobody asks any more, or asks too seldom: the oldest goes.
            else
            {
                if (came.Count == Most)
                    came.Dequeue();
                came.Enqueue(v);
            }
        }

        public Task<Value> Next()
        {
            if (came.Count > 0)
                return Task.FromResult(came.Dequeue());
            var wait = new TaskCompletionSource<Value>();
            waits.Enqueue(wait);
            return wait.Task;
        }
    }

    // Coroutines need a component.
    sealed class DoorRunner : MonoBehaviour { }
}
#endif
