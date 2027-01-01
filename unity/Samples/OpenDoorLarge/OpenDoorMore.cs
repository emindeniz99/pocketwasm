#if WASM_GUESTS
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PocketWasm.Samples
{
    // The core has types of these names too, for whoever compiles both into one assembly.
    using Task = System.Threading.Tasks.Task;
    using Type = System.Type;

    /// <summary>
    /// The large door: this file beside OpenDoor.cs. It adds private members, the best of several methods, UnityEngine, new objects, lists, waiting, and events of C#. What runs on the small door runs here too.
    /// <para>link.xml beside it says what of UnityEngine stays in the app. It has to be right on the day of the release.</para>
    /// </summary>
    public sealed partial class OpenDoor
    {
        /// <summary>Closed though its assembly is open: a class, or a member of one. Yours to add to, such as "Wallet" or "Player.Token".</summary>
        [GuestHidden]
        public readonly HashSet<string> Closed = new HashSet<string>
        {
            "UnityEngine.Security",
            "UnityEngine.Application.OpenURL",
            "UnityEngine.Application.Quit",
            "UnityEngine.Application.Unload",
        };

        // Public members of these namespaces. Not here, on purpose: files, processes, threads and reflection of .NET, the network, AndroidJavaObject, what takes addresses of memory.
        readonly Dictionary<Assembly, string[]> unity = Unity(
            "UnityEngine.CoreModule UnityEngine UnityEngine.SceneManagement UnityEngine.Events",
            "UnityEngine.UIModule UnityEngine",
            "UnityEngine.UI UnityEngine.UI UnityEngine.EventSystems",
            "Unity.TextMeshPro TMPro",
            "Unity.ugui TMPro",
            "UnityEngine.AnimationModule UnityEngine",
            "UnityEngine.AudioModule UnityEngine",
            "UnityEngine.ParticleSystemModule UnityEngine",
            "UnityEngine.TextRenderingModule UnityEngine"
        );

        static Dictionary<Assembly, string[]> Unity(params string[] lines)
        {
            var all = new Dictionary<Assembly, string[]>();
            foreach (string line in lines)
            {
                string[] words = line.Split(' ');
                try
                {
                    all[Assembly.Load(words[0])] = words;
                }
                // A game without this package.
                catch (System.IO.IOException) { }
            }
            return all;
        }

        partial void MoreNamed(string name, ref Type? found)
        {
            foreach (Assembly one in unity.Keys)
                if (found == null && one.GetType(name, false) is Type t && IsOpen(t))
                    found = t;
        }

        partial void MoreOpen(Type t, Type? of, string member, ref bool isOpen)
        {
            // Lists and dictionaries, whatever is in them.
            isOpen |= t.IsGenericType && t.Namespace == "System.Collections.Generic";
            if (unity.TryGetValue(t.Assembly, out string[]? names))
                isOpen |= t.IsVisible && Array.IndexOf(names, t.Namespace ?? "", 1) > 0;
            isOpen &= t != typeof(Signal) && t != typeof(DoorRunner);
            for (Type? outer = t; outer != null; outer = outer.DeclaringType)
                isOpen &= !Closed.Contains(NameOf(outer));
            // get_Token and <Token>k__BackingField belong to Token. A class below can hide it or make it anew.
            if (member.StartsWith("<", StringComparison.Ordinal))
                member = member.Substring(1, Math.Max(0, member.IndexOf('>') - 1));
            int bar = member.IndexOf('_');
            for (Type? c = of; c != null && member != ""; c = c.BaseType)
                isOpen &=
                    !Closed.Contains(NameOf(c) + "." + member)
                    && !Closed.Contains(NameOf(c) + "." + member.Substring(bar + 1));
        }

        internal bool IsOwn(Type t)
        {
            return Array.IndexOf(open, t.Assembly) >= 0;
        }

        // Of a generic type the name before the `.
        static string NameOf(Type t)
        {
            string name = (t.IsGenericType ? t.GetGenericTypeDefinition() : t).FullName ?? t.Name;
            int end = name.IndexOf('`');
            return end < 0 ? name : name.Substring(0, end);
        }

        /// <summary>An object of the scenes that are loaded, by its place and also one that is switched off: "Canvas/Shop/Price". With a class it is that component of it. Null when there is none.</summary>
        [GuestCanFail]
        public Thing? FindAt(string path, string? component = null)
        {
            Type? type = component == null ? null : Named(component);
            int slash = path.IndexOf('/');
            string first = slash < 0 ? path : path.Substring(0, slash);
            Transform? found = null;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                foreach (GameObject root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                    if (found == null && root.name == first)
                        found = slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            // Those of DontDestroyOnLoad stand in no scene, and Unity finds them when they are switched on.
            if (found == null && path.Length > 0 && GameObject.Find(path) is GameObject kept && kept != null)
                found = kept.transform;
            UnityEngine.Object? o =
                found == null ? null
                : type == null ? found.gameObject
                : found.GetComponent(type);
            return o == null ? null : new Thing(this, o, o.GetType());
        }

        /// <summary>A new object of a class or struct: "UnityEngine.Vector3" with three numbers.</summary>
        [GuestCanFail]
        public Thing Make(string type, Value[] arguments)
        {
            Type t = Named(type);
            if (t.IsAbstract || Thing.IsAddress(t))
                throw new InvalidOperationException(t + " cannot be made");
            // A struct without arguments has no constructor that reflection names.
            if (t.IsValueType && arguments.Length == 0)
                return new Thing(this, Activator.CreateInstance(t), t);
            var made = (ConstructorInfo)
                Thing.Best(
                    t,
                    "constructor",
                    t.GetConstructors(Thing.Members(IsOwn(t))),
                    arguments,
                    out object?[] given
                )!;
            return new Thing(this, Thing.Invoke(type, () => made.Invoke(given)), t);
        }

        // A word of C#, or a class.
        internal Type Kind(string type)
        {
            return type == "string" ? typeof(string)
                : type == "int" ? typeof(int)
                : type == "float" ? typeof(float)
                : type == "double" ? typeof(double)
                : type == "bool" ? typeof(bool)
                : type == "object" ? typeof(object)
                : Named(type);
        }

        /// <summary>A new array. The type is that of the entries: "string", "int", "float", "double", "bool", "object", or a class.</summary>
        [GuestCanFail]
        public Thing MakeArray(string type, Value[] items)
        {
            Type t = Kind(type);
            if (t.IsAbstract && t.IsSealed || Thing.IsAddress(t))
                throw new InvalidOperationException("no array of " + t);
            var array = Array.CreateInstance(t, items.Length);
            var made = new Thing(this, array, array.GetType());
            for (int i = 0; i < items.Length; i++)
                made.SetItem(i, items[i]);
            return made;
        }

        /// <summary>Something to give where the game wants a function without a result, such as an Action, or for the add_ of an event. Each call of it is one answer for Wait. The last 1,000 are kept.</summary>
        public Thing Callback()
        {
            return new Thing(this, new Signal(this), typeof(Signal));
        }

        DoorRunner? runner;

        // Coroutines need a component.
        internal void Start(IEnumerator routine)
        {
            if (runner == null)
            {
                var home = new GameObject("OpenDoor");
                UnityEngine.Object.DontDestroyOnLoad(home);
                runner = home.AddComponent<DoorRunner>();
            }
            runner.StartCoroutine(routine);
        }
    }

    public sealed partial class Thing
    {
        internal static BindingFlags Members(bool isOwn)
        {
            return BindingFlags.Instance | BindingFlags.Public | (isOwn ? BindingFlags.NonPublic : 0);
        }

        partial void More(string method, Value[] arguments, string name, ref bool isDone, ref Value result)
        {
            // Get and Set look for get_ and set_ here. A private field comes behind all that is public.
            if (method != name)
                for (Type? t = type; t != null; t = t.BaseType)
                    if (door.IsOwn(t) && door.IsOpen(t, type, name))
                        if (t.GetField(name, Members(true) | Own) is FieldInfo f)
                        {
                            if (arguments.Length == 0)
                                result = Give(door, f.GetValue(Alive(f.IsStatic)));
                            else if (f.IsInitOnly)
                                throw new InvalidOperationException(OpenDoor.Short(name) + " is readonly");
                            else
                                f.SetValue(Alive(f.IsStatic), Take(arguments[0], f.FieldType, name));
                            isDone = true;
                            return;
                        }
            object?[]? all = Run(method, arguments);
            isDone = all != null;
            if (all != null)
                result = Give(door, all[0]);
        }

        /// <summary>Call for a generic method whose type no argument has: "LoadAssetAsync" of "UnityEngine.Sprite". The type is a word as for makeArray, or a class.</summary>
        [GuestCanFail]
        public Value CallOf(string method, string type, Value[] arguments)
        {
            return All(Known(method, Run(method, arguments, door.Kind(type))))[0];
        }

        object?[] Known(string method, object?[]? all)
        {
            return all
                ?? throw new InvalidOperationException(
                    type + " has no " + OpenDoor.Short(method) + " that is open, or Unity took it out of the app"
                );
        }

        // The result, and behind it what stands in ref and out then. Null: there is no method of this name. of: only generic methods, with this type.
        object?[]? Run(string method, Value[] arguments, Type? of = null)
        {
            var named = new List<MethodBase>();
            for (Type? t = type; t != null; t = t.BaseType)
                if (door.IsOpen(t, type, method))
                    foreach (MethodInfo m in t.GetMethods(Members(door.IsOwn(t)) | Own))
                        if (m.Name == method && (m.IsStatic || target != null) && (of == null || m.IsGenericMethod))
                            named.Add(m.IsGenericMethod ? Closed(m, arguments, of) ?? m : m);
            if (Best(type, method, named, arguments, out object?[] given) is not MethodInfo best)
                return null;
            object? on = Alive(best.IsStatic);
            var all = new List<object?> { Invoke(method, () => best.Invoke(on, given)) };
            ParameterInfo[] parameters = best.GetParameters();
            for (int i = 0; i < given.Length; i++)
                if (parameters[i].ParameterType.IsByRef)
                    all.Add(given[i]);
            return all.ToArray();
        }

        // A generic method with its type, or null. The type is the one that a guest named, or that of the argument at its place, as the tween of SetEase<T>(T tween, Ease ease).
        static MethodInfo? Closed(MethodInfo open, Value[] arguments, Type? of)
        {
            Type[] types = open.GetGenericArguments();
            ParameterInfo[] parameters = open.GetParameters();
            for (int i = 0; i < types.Length; i++)
            {
                Type wanted = types[i];
                int at = Array.FindIndex(parameters, p => p.ParameterType == wanted);
                Type? t =
                    of != null && types.Length == 1 ? of
                    : of == null && at >= 0 && at < arguments.Length ? arguments[at].Object?.target?.GetType()
                    : null;
                if (t == null || !Allows(wanted, t))
                    return null;
                types[i] = t;
            }
            return open.MakeGenericMethod(types);
        }

        // Whether a type is what "where" asks for. il2cpp does not look, and would take the fields of one class for those of another.
        // For reflection "unmanaged" is "struct" with a mark, which il2cpp does not show. Such a method may take the address of its argument, so both refuse a struct that holds a reference.
        static bool Allows(Type wanted, Type t)
        {
            GenericParameterAttributes asks = wanted.GenericParameterAttributes;
            bool isStruct = t.IsValueType && Nullable.GetUnderlyingType(t) == null;
            return !IsAddress(t)
                && !(t.IsAbstract && t.IsSealed)
                && (
                    (asks & GenericParameterAttributes.NotNullableValueTypeConstraint) == 0
                    || isStruct && HasNoReference(t)
                )
                && ((asks & GenericParameterAttributes.ReferenceTypeConstraint) == 0 || !t.IsValueType)
                && (
                    (asks & GenericParameterAttributes.DefaultConstructorConstraint) == 0
                    || t.IsValueType
                    || !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null
                )
                && Array.TrueForAll(wanted.GetGenericParameterConstraints(), c =>
                    !c.ContainsGenericParameters && c.IsAssignableFrom(t)
                );
        }

        static bool HasNoReference(Type t)
        {
            return t.IsPrimitive
                || t.IsEnum
                || t.IsPointer
                || t.IsValueType
                    && Array.TrueForAll(
                        t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic),
                        f => HasNoReference(f.FieldType)
                    );
        }

        // The one that fits the arguments best, of the nearest class. Null when there is none at all. The order of reflection decides nothing.
        internal static MethodBase? Best(
            Type of,
            string name,
            IEnumerable<MethodBase> all,
            Value[] arguments,
            out object?[] given
        )
        {
            MethodBase? best = null;
            given = new object?[0];
            int least = int.MaxValue;
            bool isTwice = false;
            string why = "";
            foreach (MethodBase m in all)
            {
                object?[]? values = Fit(m, arguments, out int cost, ref why);
                if (values == null || cost > least)
                    continue;
                if (cost == least)
                {
                    isTwice |= m.DeclaringType == best!.DeclaringType;
                    continue;
                }
                isTwice = false;
                least = cost;
                best = m;
                given = values;
            }
            if (isTwice || best == null && why != "")
                throw new InvalidOperationException(
                    of
                        + "."
                        + name
                        + (
                            isTwice
                                ? ": more than one fits these arguments as well"
                                : " does not take these arguments: " + why
                        )
                );
            return best;
        }

        static object?[]? Fit(MethodBase m, Value[] arguments, out int cost, ref string why)
        {
            cost = 0;
            ParameterInfo[] parameters = m.GetParameters();
            var values = new object?[parameters.Length];
            int used = 0;
            why = m.ContainsGenericParameters
                ? "it is generic, and its type is not that of an argument: name one that it allows, with callOf"
                : "it gives an address";
            if (m.ContainsGenericParameters || m is MethodInfo method && IsAddress(method.ReturnType))
                return null;
            for (int i = 0; i < values.Length; i++)
            {
                ParameterInfo p = parameters[i];
                Type t = p.ParameterType.IsByRef ? p.ParameterType.GetElementType()! : p.ParameterType;
                why = "argument " + (used + 1) + " has to be a " + t;
                if (IsAddress(t))
                    return null;
                // The method fills it.
                if (p.ParameterType.IsByRef && p.IsOut && !p.IsIn)
                    continue;
                if (used == arguments.Length)
                {
                    if (!p.IsOptional)
                        return null;
                    values[i] = p.HasDefaultValue ? p.DefaultValue : null;
                    cost++;
                    continue;
                }
                Value a = arguments[used++];
                if (!Fits(a, t, out values[i]))
                    return null;
                Type inner = Nullable.GetUnderlyingType(t) ?? t;
                // How far a value is from the type. A whole number goes to int before long, double and float.
                cost +=
                    inner == typeof(object) ? 5
                    : a.Number != null
                        ? inner == typeof(int) ? 0
                            : inner == typeof(long) ? 1
                            : inner == typeof(double) ? 2
                            : inner == typeof(float) ? 3
                            : 4
                    : values[i]?.GetType() == inner ? 0
                    : 1;
            }
            why = "it takes " + used;
            return used == arguments.Length ? values : null;
        }

        static partial void MoreFits(Value a, Type t, ref object? v)
        {
            if (a.Object == null)
                return;
            // A class itself goes where a Type is wanted, and nowhere else.
            if (a.Object.target == null && t == typeof(Type))
                v = a.Object.type;
            if (a.Object.target is Signal signal && typeof(Delegate).IsAssignableFrom(t))
                v = signal.As(t);
        }

        /// <summary>Call for a method with ref or out: the result, and behind it what these have then. An out takes no argument.</summary>
        [GuestCanFail]
        public Value[] CallAll(string method, Value[] arguments)
        {
            return All(Known(method, Run(method, arguments)));
        }

        Value[] All(object?[] objects)
        {
            var all = new Value[objects.Length];
            for (int i = 0; i < all.Length; i++)
                all[i] = Give(door, objects[i]);
            return all;
        }

        /// <summary>What is in an array, a list or anything else that foreach takes, up to most and 10,000. Of a dictionary each key, and its value behind it.</summary>
        [GuestCanFail]
        public Value[] Items(int most = 1000)
        {
            object? target = Alive(false);
            most = Math.Min(most, 10000);
            var all = new List<object?>();
            if (target is IDictionary map)
                for (IDictionaryEnumerator e = map.GetEnumerator(); all.Count + 1 < most && e.MoveNext(); )
                {
                    all.Add(e.Key);
                    all.Add(e.Value);
                }
            else
                foreach (
                    object? one in target as IEnumerable ?? throw new InvalidOperationException(type + " has no items")
                )
                {
                    if (all.Count >= most)
                        break;
                    all.Add(one);
                }
            return All(all.ToArray());
        }

        /// <summary>Puts a value into an array or a list.</summary>
        [GuestCanFail]
        public void SetItem(int index, Value value)
        {
            IList list = Alive(false) as IList ?? throw new InvalidOperationException(type + " has no places");
            if (index < 0 || index >= list.Count)
                throw new InvalidOperationException("there is no place " + index);
            Type t =
                type.IsArray ? type.GetElementType()!
                : type.IsGenericType ? type.GetGenericArguments()[0]
                : typeof(object);
            list[index] = Take(value, t, "item " + index);
        }

        /// <summary>Waits for a Task, for an operation of Unity such as a scene that loads, for a coroutine that the game has not started, or for the next call of a callback.</summary>
        [GuestCanFail]
        public Task<Value> Wait()
        {
            object? target = Alive(false);
            var end = new TaskCompletionSource<Value>();
            if (target is Task task)
                task.GetAwaiter().OnCompleted(() => End(task, end));
            else if (target is Signal signal)
                signal.Next(end);
            else if (target is AsyncOperation operation)
                operation.completed += done => end.SetResult(Give(door, done));
            else if (target is IEnumerator routine)
                door.Start(Steps(routine, end));
            else
                throw new InvalidOperationException(type + " is nothing to wait for");
            return end.Task;
        }

        void End(Task task, TaskCompletionSource<Value> end)
        {
            try
            {
                Exception? e = task.Exception?.InnerException;
                if (e != null || task.IsCanceled)
                    throw new InvalidOperationException(
                        e == null ? "the game cancelled it" : e.GetType().Name + ": " + e.Message
                    );
                // This line keeps Result in the app, and the next one finds it by its name.
                object? result = task is Task<object?> any ? any.Result : null;
                for (Type? t = task.GetType(); t != null && result == null; t = t.BaseType)
                    if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Task<>))
                        result = t.GetProperty("Result")?.GetValue(task);
                // A Task without a value has one inside that nobody shall see.
                end.SetResult(result?.GetType().Name == "VoidTaskResult" ? default : Give(door, result));
            }
            catch (Exception e)
            {
                end.SetException(e);
            }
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
                    end.SetException(new InvalidOperationException(e.GetType().Name + ": " + e.Message));
                    yield break;
                }
                yield return routine.Current;
            }
            end.SetResult(default);
        }
    }

    // Stands where the game wants a function without a result.
    sealed class Signal
    {
        const int Most = 1000;
        readonly OpenDoor door;
        readonly Queue<object?> came = new Queue<object?>();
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
            Type[] types = Array.ConvertAll(invoke.GetParameters(), p => p.ParameterType);
            if (types.Length > 2 || Array.Exists(types, Thing.IsAddress))
                return null;
            // The code for texts is that for all classes, and names the two methods for the linker.
            MethodInfo came =
                types.Length == 0
                    ? new Action(Came).Method
                    : (types.Length == 1 ? new Action<string>(Came).Method : new Action<string, string>(Came).Method)
                        .GetGenericMethodDefinition()
                        .MakeGenericMethod(types);
            return Delegate.CreateDelegate(t, this, came);
        }

        void Came()
        {
            Add(null);
        }

        void Came<T>(T one)
        {
            Add(one);
        }

        // Two arguments are an array.
        void Came<T, U>(T one, U two)
        {
            Add(new object?[] { one, two });
        }

        void Add(object? v)
        {
            if (waits.Count > 0)
            {
                End(waits.Dequeue(), v);
                return;
            }
            // Nobody asks any more, or asks too seldom: the oldest goes.
            if (came.Count == Most)
                came.Dequeue();
            came.Enqueue(v);
        }

        public void Next(TaskCompletionSource<Value> end)
        {
            if (came.Count > 0)
                End(end, came.Dequeue());
            else
                waits.Enqueue(end);
        }

        // A value that no guest can have is an error of the guest, and not of the game that called.
        void End(TaskCompletionSource<Value> end, object? v)
        {
            try
            {
                end.SetResult(Thing.Give(door, v));
            }
            catch (InvalidOperationException e)
            {
                end.SetException(e);
            }
        }
    }

    sealed class DoorRunner : MonoBehaviour { }
}
#endif
