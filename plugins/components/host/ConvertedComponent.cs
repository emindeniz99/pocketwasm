// The game's side of a component that ComponentConverter.cs or join.mjs made a module of. It has the names of the loader for components (WASM_COMPONENTS), in a namespace of its own: a game takes one of the two.
#if WASM_NO_STACKS
// The tasks of async functions are stacks.
#define WASM_NO_ASYNC
#endif
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
#if !WASM_NO_PAUSE
using System.Diagnostics;
#endif

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace WasmCore.Converted
{
    /// <summary>A value that is one of several cases: a variant, an enum, a result (0 ok, 1 error), and an option inside of another option.</summary>
    public sealed class Case
    {
        /// <summary>Which case it is, from 0 on, in the order of the interface.</summary>
        public readonly int Index;

        /// <summary>What the case has with it, or null.</summary>
        public readonly object Value;

        /// <summary>The name of the case in the interface. Null for one that C# made by its number.</summary>
        public readonly string Name;

        public Case(int index, object value = null)
            : this(index, value, null) { }

        /// <summary>A case by its name in the interface.</summary>
        public Case(string name, object value = null)
            : this(-1, value, name) { }

        internal Case(int index, object value, string name)
        {
            Index = index;
            Value = value;
            Name = name;
        }

        public static Case Ok(object value = null)
        {
            return new Case(0, value);
        }

        public static Case Error(object value = null)
        {
            return new Case(1, value);
        }

        public override string ToString()
        {
            return (Name ?? Index.ToString()) + (Value == null ? "" : "(" + Value + ")");
        }
    }

    /// <summary>A resource that a component made, in the hands of C#. Give it back to a function that wants it, or let it go with <see cref="ComponentInstance.Drop"/>.</summary>
    public sealed class ComponentResource
    {
        internal ComponentInstance Of;
        internal int Type,
            Thing;

        // Gone, or only lent for a call that is over.
        internal bool IsGone;

        // The next one that the same call lent, and how many calls have this one on loan.
        internal ComponentResource Next;
        internal int Lends;

        /// <summary>Whether it belongs to C# now. A borrowed one is only good until the function returns that got it.</summary>
        public bool IsOwned { get; internal set; }
    }

    /// <summary>What a function of C# sees of a call that a component makes.</summary>
    public sealed class HostCall
    {
        /// <summary>The arguments: bool, byte to ulong, float, double, a char as int, string, byte[] and other arrays of numbers, object[] for any other list, for a record and a tuple, <see cref="Case"/>, null or the value for an option, uint for flags, <see cref="ComponentResource"/> or your own object for a resource.</summary>
        public object[] Arguments { get; internal set; }
        internal Store Store;

        // What the function returned, and where the component wants a result that is more than a register.
        internal object Gave;
        internal int To;

        /// <summary>Takes fuel for work whose size the component chose.</summary>
        public void Spend(long steps)
        {
            if (steps < 0)
                throw Values.Trap("a length below zero");
            Store.Spend(steps);
        }

        internal ComponentInstance One;
#if !WASM_NO_PAUSE
        internal bool IsLater;
        internal volatile bool IsDone;
        internal object Result;

        // Goes on with the module: with the result, or without it. Null before the function of the game is over, and when it was used.
        internal Action<bool> Goes;

        // Its neighbours among those that wait.
        internal HostCall Next,
            Last;

        /// <summary>Whether the component does not want the result any more.</summary>
        public bool IsCancelled { get; internal set; }
#endif
#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
        internal Type Gives;

        /// <summary>The two ends of a new stream or future for the result of this function: the component gets what this gives, and the game writes into <paramref name="writer"/>.</summary>
        /// <param name="at">Where its type stands when the result is a tuple, or -1 when it is the result itself.</param>
        public ComponentStream Stream(int at, out ComponentStream writer)
        {
            return ComponentStream.Pair(One, at < 0 ? Gives : Gives.Of[at], out writer);
        }
#endif

        public object this[int i]
        {
            get
            {
                // A component of a stranger says itself what it gives.
                if ((uint)i >= (uint)Arguments.Length)
                    throw Values.Trap("the component gives a C# function fewer arguments than it needs");
                return Arguments[i];
            }
        }

#if !WASM_NO_PAUSE
        /// <summary>Says that the result comes later: what the function returns does not count then. Give it with <see cref="Done"/>. Only for calls that began with <see cref="ComponentInstance.Begin"/>.</summary>
        public HostCall Later()
        {
            IsLater = true;
            return this;
        }

        /// <summary>Gives the result. May come from another thread.</summary>
        public void Done(object result = null)
        {
            if (IsDone)
                throw new InvalidOperationException("the result is there already");
            Result = result;
            IsDone = true;
            // After the other two, for this may be another thread.
            One.HasCome = true;
        }
#endif
    }

    /// <summary>What a component may use: functions and resources of C#.</summary>
    public sealed class ComponentImports
    {
        internal readonly Dictionary<string, object> Items = new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>With this a function that nobody gives is no error until the component calls it.</summary>
        public bool MissingFunctionsTrap;

        // Versions that work together have one name: 0.2.1 and 0.2.6 are both 0.2, 1.2.3 and 1.4.0 are both 1.
        internal static string Key(string where, string name)
        {
            int at = where.IndexOf('@');
            for (int from = at + 1; at >= 0 && where.IndexOf('-', at) < 0; )
            {
                int dot = where.IndexOf('.', from);
                if (dot < 0)
                    break;
                if (dot - from != 1 || where[from] != '0')
                {
                    where = where.Substring(0, dot);
                    break;
                }
                from = dot + 1;
            }
            return where + "#" + name;
        }

        /// <summary>Gives a function that a component imports by itself, outside of an interface.</summary>
        public ComponentImports Add(string name, Func<HostCall, object> function)
        {
            return Add("", name, function);
        }

        /// <summary>Gives a function of an interface, such as Add("game:host/log@1.0.0", "say", c => { Say((string)c[0]); return null; }). Versions that work together are the same.</summary>
        public ComponentImports Add(string @interface, string name, Func<HostCall, object> function)
        {
            Items[Key(@interface, name)] = function ?? throw new ArgumentNullException(nameof(function));
            return this;
        }

        /// <summary>Says what happens when a component lets go of a resource that C# made: the object that a function gave for it.</summary>
        public ComponentImports AddResource(string @interface, string name, Action<object> dropped = null)
        {
            Items[Key(@interface, "[resource-drop]" + name)] = dropped;
            return this;
        }
    }

    // A type as the converter tells it, with the place of everything in it.
    sealed class Type
    {
        public int Kind,
            Size,
            Align,
            Registers,
            ValueAt,
            Selector,
            Deep = 1;
        public Type[] Of;
        public int[] At;
        public string[] Names;

        // Whether it has all that reading a value takes for granted. Places are checked when they are used.
        public bool IsWhole
        {
            get
            {
                int parts = 0,
                    most = 0,
                    missing = 0;
                foreach (Type one in Of)
                    if (one == null)
                        missing++;
                    else
                    {
                        parts += one.Registers;
                        most = Math.Max(most, one.Registers);
                    }
                bool isMany = Registers == 17;
                switch (Kind)
                {
                    case Values.Text:
                        return Registers == 2;
                    case Values.List:
                    case Values.Map:
                        return Registers == 2 && Of.Length == 1 && missing == 0;
                    case Values.Fixed:
                        return Of.Length == 1
                            && missing == 0
                            && ValueAt > 0
                            && (isMany || Registers == (long)ValueAt * parts);
                    case Values.Record:
                    case Values.Tuple:
                        return missing == 0 && (isMany || Registers == parts);
                    case Values.Flags:
                        return Registers == 1 && Names.Length > 0 && Names.Length <= 32;
                    case Values.Variant:
                    case Values.Enum:
                    case Values.Option:
                    case Values.Result:
                        return (Selector == 1 || Selector == 2 || Selector == 4)
                            && (isMany || Registers == most + 1)
                            && (
                                Kind == Values.Enum ? Of.Length == 0 && Names.Length > 0
                                : Kind == Values.Variant ? Of.Length == Names.Length && Of.Length > 0
                                : Of.Length == 2 && (Kind == Values.Result || Of[1] != null)
                            );
                    case Values.Stream:
                    case Values.Future:
                        return Registers == 1 && Of.Length == 1;
                    case Values.Own:
                    case Values.Borrow:
                        return Registers == 1;
                    default:
                        // Bool to char: their sizes, as digits.
                        return Kind <= Values.Char && Registers == 1 && Size == "111224488484"[Kind] - '0';
                }
            }
        }
    }

    sealed class Resource
    {
        // IsPlain: a handle is the number of the game's object. Else the module has handles of its own, because two components in it use the resource.
        public bool IsGames,
            IsPlain;
        public int Home;

        // The name of the function that hears of its end.
        public string Drops;
    }

    sealed class Told
    {
        // IsAsync: with the option async, so a function of the game has four registers and always a place for its result.
        public bool IsExport,
            HasAfter,
            IsAsync;
        public string Interface,
            Name,
            Core,
            Key;
        public Type Takes,
            Gives;
        public int Memory,
            Realloc,
            Encoding,
            Inst;

        // How many registers its arguments have at most, and what they are then.
        public int Most
        {
            get { return IsAsync && !IsExport ? 4 : 16; }
        }

        // Whether its result has a place in memory.
        public bool HasPlace
        {
            get { return Gives != null && (Gives.Registers > 1 || IsAsync && !IsExport); }
        }
    }

    /// <summary>The module that was made of a component, read and checked.</summary>
    public sealed class ComponentModule
    {
        /// <summary>The module itself.</summary>
        public readonly Module Module;
        internal readonly Told[] Functions;

        // Which memory streams to C# have their values in.
        internal int RuntimeMemory;
        internal readonly Resource[] Resources;
        readonly byte[] b;
        int at;

        public ComponentModule(byte[] file)
            : this(file, new Module(file)) { }

        internal ComponentModule(byte[] file, Module module)
        {
            b = file;
            Module = module;
            // Whoever made the file made this part of it too.
            try
            {
                Read(out Functions, out Resources);
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                throw new WasmTrap(TrapKind.Malformed, "the types in this module are damaged", e);
            }
            b = null;
        }

        void Read(out Told[] functions, out Resource[] resources)
        {
            for (at = 8; at < b.Length; )
            {
                int id = b[at++],
                    length = Number(),
                    end = at + length;
                if (id == 0 && Text() == "component")
                    break;
                at = end;
            }
            if (at >= b.Length)
                throw new WasmTrap(TrapKind.Malformed, "nobody made this module of a component");
            var types = new Type[Count() + 1];
            for (int i = 1; i < types.Length; i++)
            {
                Type t = types[i] = new Type
                {
                    Kind = b[at++],
                    Size = Number(),
                    Align = Number(),
                    Registers = Number(),
                    ValueAt = Number(),
                    Selector = Number(),
                };
                t.Of = new Type[Count()];
                t.At = new int[t.Of.Length];
                for (int k = 0; k < t.Of.Length; k++)
                {
                    // Only types before this one are there.
                    t.Of[k] = types[Number()];
                    t.At[k] = Number();
                    if (t.Of[k] != null && t.Of[k].Deep >= t.Deep)
                        t.Deep = t.Of[k].Deep + 1;
                }
                t.Names = new string[Count()];
                for (int k = 0; k < t.Names.Length; k++)
                    t.Names[k] = Text();
                if (!t.IsWhole)
                    throw Damaged();
            }
            resources = new Resource[Count() + 1];
            for (int i = 1; i < resources.Length; i++)
            {
                int kind = b[at++];
                resources[i] = new Resource
                {
                    IsGames = kind > 0,
                    IsPlain = kind == 2,
                    Home = Number(),
                    Drops = Text() + "#[resource-drop]" + Text(),
                };
            }
            foreach (Type t in types)
                if (
                    t != null
                    && (t.Kind == Values.Own || t.Kind == Values.Borrow)
                    && (t.ValueAt <= 0 || t.ValueAt >= resources.Length)
                )
                    throw Damaged();
            RuntimeMemory = Number();
            functions = new Told[Count()];
            for (int i = 0; i < functions.Length; i++)
            {
                Told one = functions[i] = new Told
                {
                    IsExport = b[at++] == 1,
                    Interface = Text(),
                    Name = Text(),
                    Core = Text(),
                    Takes = types[Number()],
                    Gives = types[Number()],
                    Memory = Number(),
                    Realloc = Number(),
                    Encoding = b[at++],
                    Inst = Number(),
                    HasAfter = b[at++] == 1,
                    IsAsync = b[at++] == 1,
                };
                one.Key = ComponentImports.Key(one.Interface, one.Name);
                if (one.Takes.Deep > 100 || one.Gives != null && one.Gives.Deep > 100)
                    throw new WasmTrap(TrapKind.Limit, "types inside of types, too deep");
                if (one.Takes.Kind != Values.Tuple)
                    throw Damaged();
            }
        }

        // How many follow, each at least one byte.
        int Count()
        {
            int n = Number();
            if (n < 0 || n > b.Length - at)
                throw Damaged();
            return n;
        }

        static WasmTrap Damaged()
        {
            return new WasmTrap(TrapKind.Malformed, "the types in this module are damaged");
        }

        int Number()
        {
            int x = 0;
            for (int bits = 0; ; bits += 7)
            {
                int one = b[at++];
                x |= (one & 127) << bits;
                if (one < 128)
                    return x;
            }
        }

        string Text()
        {
            int length = Number();
            at += length;
            return Encoding.UTF8.GetString(b, at - length, length);
        }
    }

    /// <summary>A component that runs. Its functions have names such as "add", or "game:plugin/shop@1.0.0#buy" when an interface has them.</summary>
    public sealed class ComponentInstance
    {
        /// <summary>The instance of the module.</summary>
        public readonly Instance Instance;
        readonly Told[] functions;
        internal readonly Resource[] Resources;
        internal readonly int RuntimeMemory;
        readonly Store store;

        // The objects of the game that components hold as a resource, by their number, and calls of C# whose result comes later. Beside each one which resource it is, or 0 for a call. next: how many functions of C# it is lent to, and for a free place the number of the next one.
        object[] things = new object[8];
        int[] kinds = new int[8],
            next = new int[8];
        int free,
            used = 1;

        // A module that runs calls C#, or C# works for it. isBroken: an error left it in the middle of something, so nothing may go on.
        bool isRunning,
            isBroken;
#if !WASM_NO_PAUSE

        // The calls of C# functions that give their results later, and whether one of them has: Done may come from another thread.
        HostCall waits;
        internal volatile bool HasCome;

        // What needs the module while a call stands in the middle of it, maybe in the allocator of a component. It is done where the next call begins or waits, or between two tasks.
        Action wants;

        // Without tasks: the calls that began and are not over, the newest first. One that began later has to end first, for all have their variables on one stack of the component. isApart: the newest one waits for C#, so others may come in.
        ComponentCall top;
        bool isApart;

        // Does something with the module: now, or as soon as that is safe.
        internal void Enter(Action what)
        {
            MustLive();
            bool isNow = isRunning || top == null || isApart;
#if !WASM_NO_ASYNC
            if (tasks != null)
                isNow = tasks.CanEnter;
#endif
            if (isNow)
                Do(what);
            else
                Again(what);
        }

        // For what is not possible yet: again when the next one asks.
        internal void Again(Action what)
        {
            wants += what;
        }

        // Nothing stands in the middle now.
        void Entered()
        {
            Action all = wants;
            wants = null;
            all?.Invoke();
            if (!HasCome)
                return;
            HasCome = false;
            for (HostCall one = waits; one != null; one = one.Next)
            {
                // The component chose how many there are.
                if (store.IsBusy)
                    store.Spend(1);
                if (one.IsDone)
                    End(one, true);
            }
        }

        void End(HostCall one, bool gives)
        {
            if (one.Goes == null)
                return;
            if (one.Last == null)
                waits = one.Next;
            else
                one.Last.Next = one.Next;
            if (one.Next != null)
                one.Next.Last = one.Last;
            Action<bool> goes = one.Goes;
            one.Goes = null;
            goes(gives);
        }

        // Without tasks. Goes on with the newest call until this one is done, or without one until nothing can go on. settles: only until no call stands in the middle of the module.
        internal bool GoOn(ComponentCall call, long steps, bool settles = false)
        {
            // Before anything is touched, for this is a mistake of the game and no end of the component.
            if (isRunning || Instance.Store.IsBusy)
                throw new InvalidOperationException("the component is running");
            while (true)
            {
                MustLive();
                if (top == null || isApart)
                {
                    Do(Entered);
                    if (settles)
                        return true;
                    if (call != null && call.Code == null)
                    {
                        call.Start();
                        call.Below = top;
                        top = call;
                        isApart = false;
                    }
                }
                ComponentCall now = top;
                if (now == null || now.Code.IsWaiting)
                    return false;
                long before = now.Code.Steps;
                bool isDone = false;
                // It is out of the list while it runs, for after an error it is no more.
                top = now.Below;
                now.IsOver = true;
                Do(() => isDone = now.Code.Run(steps));
                // Those below wait for C#, for else this one had not begun.
                isApart = isDone || now.Code.IsWaiting;
                if (isDone)
                    Do(now.Take);
                else
                    top = now;
                now.IsOver = false;
                if (now == call && isDone)
                    return true;
                if ((steps -= now.Code.Steps - before) <= 0)
                    return false;
            }
        }

        // Whether nothing can go on before C# gives a result.
        internal bool IsWaiting
        {
            get
            {
                if (HasCome)
                    return false;
#if !WASM_NO_ASYNC
                if (tasks != null)
                    return tasks.IsIdle;
#endif
                return top != null && isApart && top.Code.IsWaiting;
            }
        }

        // Everything ends, and the store gets the memory of what stands still back.
        internal void Stop()
        {
            if (isRunning)
                throw new InvalidOperationException("the component is running");
            isBroken = true;
            for (; top != null; top = top.Below)
                top.End();
        }
#endif

        internal void MustLive()
        {
#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
            tasks?.MustLive();
#endif
            if (isBroken)
                throw Values.Trap("cannot enter component instance: an error stopped the components of this store");
        }

        // A trap can come in the middle of an allocator, so nothing goes in there again. False: nobody catches it here, for that would keep the stack of each turn.
        bool Breaks()
        {
            isBroken = true;
            return false;
        }

        // An exception of the game leaves the module where that called C#, and it can be called again. But not when others stand below: the module still believes to be in the middle of the inner call.
        internal void Do(Action what)
        {
#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
            if (tasks != null)
            {
                tasks.Do(null, what);
                return;
            }
#endif
            bool was = isRunning,
                isRight = false;
            isRunning = true;
            try
            {
                what();
                isRight = true;
            }
            catch (WasmTrap) when (Breaks())
            {
                throw;
            }
            finally
            {
                isRunning = was;
                if (!isRight)
#if !WASM_NO_PAUSE
                {
                    isBroken |= was || top != null;
                    if (!was && !Instance.Store.IsBusy)
                        for (; top != null; top = top.Below)
                            top.End();
                }
#else
                    isBroken |= was;
#endif
            }
        }

#if !WASM_NO_PAUSE && !WASM_NO_ASYNC

        // When a component has functions that are async, each call is a task.
        readonly ComponentTasks tasks;
        internal ComponentTasks Tasks
        {
            get { return tasks; }
        }

        /// <summary>The two ends of a new stream or future for a parameter of a function: call it with what this gives, and write into <paramref name="writer"/>.</summary>
        /// <param name="parameter">Which one, from 0 on.</param>
        public ComponentStream Stream(string name, int parameter, out ComponentStream writer)
        {
            return ComponentStream.Pair(this, (Find(name) ?? throw Missing(name)).Takes.Of[parameter], out writer);
        }

        internal bool Go(TaskCall call, long steps)
        {
            if (call.Error == null)
                Asks();
            return call.Run(steps);
        }

        // Whether C# has something for the module before the next turn.
        void Asks()
        {
            if (!tasks.IsRunning && (wants != null || HasCome))
            {
                tasks.MustLive();
                tasks.Want();
            }
        }
#endif

        /// <summary>Links the module and starts it.</summary>
        /// <param name="services">What the plugins for WASI need, or null.</param>
        public ComponentInstance(
            ComponentModule component,
            ComponentImports imports = null,
            Services services = null,
            Store store = null
        )
            : this(component, imports, services?.AddTo(new Imports()), store)
        {
            this.services = services;
        }

        // What a program wrote is on the disk when it ends.
        readonly Services services;

        /// <param name="raw">What plugins need, such as Services.AddTo gives. This adds to it.</param>
        public ComponentInstance(ComponentModule component, ComponentImports imports, Imports raw, Store store = null)
        {
            raw = raw ?? new Imports();
            this.store = store = store ?? new Store();
            imports = imports ?? new ComponentImports();
            Resources = component.Resources;
            RuntimeMemory = component.RuntimeMemory;
            functions = component.Functions;
            Instance one = null;
#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
            if (ComponentTasks.Has(component.Module))
                tasks = new ComponentTasks(raw, store)
                {
                    Enters = Entered,
                    Cancelled = (i, isOver) =>
                    {
                        var call = (HostCall)things[Check(i, 0)];
                        // Its result may be there already, and the component does not know that yet.
                        if (isOver)
                            Free(i);
                        else if (!call.IsCancelled)
                        {
                            call.IsCancelled = call.Goes != null;
                            End(call, false);
                        }
                    },
                };
#else
            if (Array.IndexOf(component.Module.ExportNames, "task loop") >= 0)
                throw new WasmTrap(
                    TrapKind.Unlinkable,
                    "the component has async functions, and WASM_NO_ASYNC took them out of this build"
                );
#endif
            foreach (Told told in functions)
            {
                if (told.IsExport)
                    continue;
                imports.Items.TryGetValue(told.Key, out object found);
                if (told.Name.StartsWith("[resource-drop]", StringComparison.Ordinal))
                {
                    int kind = Resources.Length - 1;
                    while (kind > 0 && Resources[kind].Drops != told.Interface + "#" + told.Name)
                        kind--;
                    // A module that no converter made. No object has this number.
                    kind = kind == 0 ? -1 : kind;
                    raw.Add(told.Interface, told.Core, null, c =>
                    {
                        object thing = things[CheckFree(c.Int(0), kind)];
                        Free(c.Int(0));
                        // The end of what was only lent is no end for the game.
                        if (thing is Loan loan)
                            loan.IsOver = true;
                        else
                            (found as Action<object>)?.Invoke(thing);
                        return 0;
                    });
                }
                else if (found is Func<HostCall, object> f)
                    raw.Add(told.Interface, told.Core, null, c => FromComponent(told, f, c));
                else if (imports.MissingFunctionsTrap)
                    raw.Add(told.Interface, told.Core, null, c =>
                        throw Values.Trap("nothing gives the function " + told.Interface + "#" + told.Name)
                    );
                else
                    throw new WasmTrap(
                        TrapKind.Unlinkable,
                        "unknown import: " + told.Interface + "#" + told.Name + ". ComponentImports.Add has to give it"
                    );
            }
            // Its start functions may call C# already, before the constructor is through.
            Instance = one = new Instance(component.Module, raw, store);
            CheckHelpers();
#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
            if (tasks != null)
                tasks.Instance = one;
#endif
        }

        internal Values Of(Told told, Instance caller)
        {
            return new Values(this, told, Instance ?? caller);
        }

        // How many turns from a component to C# this thread is in, whatever component and store: all of them share its stack.
        [ThreadStatic]
        static int deep;

        // One turn: how many of them fit on a stack decides this method, so all that comes before and after stands in others.
        long FromComponent(Told told, Func<HostCall, object> f, Call c)
        {
            Values v = Of(told, c.Caller);
            HostCall call = Lifted(told, v, c);
            // A turn from C# into the component and back takes 1 to 3 KB of the thread's stack, more than Limits.Nesting counts for it.
            if (deep == 62)
                throw new WasmTrap(TrapKind.Limit, "C# and components call each other too deep");
            deep++;
            bool isRight = false;
            try
            {
                call.Gave = f(call);
                isRight = true;
            }
            finally
            {
                deep--;
                if (!isRight)
                    v.End();
            }
            // The function may have called the component and taken its error for itself.
            MustLive();
#if !WASM_NO_PAUSE
            if (call.IsLater)
                return Later(told, v, call, c);
#endif
            v.End();
            return v.Give(call.Gave, call.To);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        HostCall Lifted(Told told, Values v, Call c)
        {
            int count = told.Takes.Registers > told.Most ? 1 : told.Takes.Registers;
            var registers = new long[Math.Max(1, count)];
            for (int i = 0; i < count; i++)
                registers[i] = c.Long(i);
            return new HostCall
            {
                To = told.HasPlace ? c.Int(count) : 0,
                Arguments = v.LiftAll(registers),
                Store = store,
                One = this,
#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
                Gives = told.Gives,
#endif
            };
        }
#if !WASM_NO_PAUSE

        [MethodImpl(MethodImplOptions.NoInlining)]
        long Later(Told told, Values v, HostCall call, Call c)
        {
            Pending pending = c.Wait();
            // The game has the arguments until it gives the result, and the component chose how many calls wait at a time.
            long held = v.Taken + 1000;
            store.Take(held, "arguments of calls that wait");
#if !WASM_NO_ASYNC
            if (told.IsAsync)
                tasks.Later(Keep(call, 0));
#endif
            call.Goes = gives =>
            {
                store.Take(-held, null);
                v.End();
                // Nobody looks at the place of a result that nobody wants.
                long r = gives ? v.Give(call.Result, call.To) : 0;
                if (told.Gives == null || told.HasPlace)
                    pending.Done();
                else
                    pending.Done(r);
            };
            if (waits != null)
                waits.Last = call;
            call.Next = waits;
            waits = call;
            return 0;
        }
#endif

        /// <summary>Whether it gives a function of this name.</summary>
        public bool Has(string name)
        {
            return Find(name) != null;
        }

        Told Find(string name)
        {
            int at = name.IndexOf('#');
            name =
                at < 0
                    ? ComponentImports.Key("", name)
                    : ComponentImports.Key(name.Substring(0, at), name.Substring(at + 1));
            foreach (Told told in functions)
                if (told.IsExport && told.Key == name)
                    return told;
            return null;
        }

        /// <summary>Calls a function. For the types of values see <see cref="HostCall.Arguments"/>.</summary>
        /// <returns>The result, or null when there is none.</returns>
        public object Call(string name, params object[] arguments)
        {
#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
            if (tasks != null)
            {
                if (tasks.IsRunning)
                    return new ComponentCall(this, Find(name) ?? throw Missing(name), arguments, true).Result;
                ComponentCall one = Begin(name, arguments);
                // It comes back early when an older call is done.
                long all = Instance.Store.MostSteps,
                    before = tasks.Steps,
                    left = all;
                while (!one.Run(left))
                {
                    if (one.IsWaiting)
                        throw new InvalidOperationException(
                            "the component waits for a function of C#: call it with Begin"
                        );
                    // Coming back costs C# something too, and a module can do it at each step.
                    all -= 100;
                    if ((left = all - (tasks.Steps - before)) <= 0)
                    {
                        tasks.Stop();
                        throw NoFuel();
                    }
                }
                return one.Result;
            }
#endif
            Values v = Start(name, out Function f);
#if !WASM_NO_PAUSE
            if (!isRunning && (top != null && !isApart || wants != null) && !GoOn(null, Instance.Store.MostSteps, true))
                throw NoFuel();
#endif
            MustLive();
            object result = null;
            Do(() =>
            {
                long[] registers = v.LowerAll(arguments);
                if (registers != null)
                    result = v.Take(f.Call(registers));
            });
            return v.Wrong == null ? result : throw v.Wrong;
        }

#if !WASM_NO_PAUSE
        static WasmTrap NoFuel()
        {
            return new WasmTrap(TrapKind.Limit, "out of fuel: more steps than Limits.Fuel. An endless loop?");
        }

        /// <summary>A call that can take many frames. Nothing runs before <see cref="ComponentCall.Run"/>, which also says when an argument is wrong; do not change arrays among the arguments before it is done. Several may be open at a time. In a component without async functions the one that began last goes on first.</summary>
        public ComponentCall Begin(string name, params object[] arguments)
        {
            Told told = Find(name) ?? throw Missing(name);
            MustLive();
#if !WASM_NO_ASYNC
            if (tasks != null)
                return new ComponentCall(this, told, arguments, false);
#endif
            return new ComponentCall(this, told, arguments);
        }
#endif

        static WasmTrap Missing(string name)
        {
            return new WasmTrap(TrapKind.Unlinkable, "the component exports no function " + name);
        }

        Values Start(string name, out Function f)
        {
            Told told = Find(name) ?? throw Missing(name);
            f = Instance.Function(told.Core);
            return Of(told, Instance);
        }

        // Somebody may send a module that no converter made, or an older one. The functions that C# calls have the types of the converter, or nothing is called at all.
        void CheckHelpers()
        {
            Check(
                Instance,
                "cabi_realloc iiii:i,handle give iii:i,handle take iii:i,handle lend iii:i,handle thing iii:i,handle end ii:,stream pair iii:l,stream event i:i,stream flow iii:i,stream end i:i,stream take iiii:i,stream give iiii:i,stream room iiii:i",
                false
            );
            for (int i = 1; Instance.Export("realloc " + i) != null; i++)
                Check(Instance, "realloc " + i + " iiii:i", true);
            foreach (Told told in functions)
                // With tasks it is no function but the place of its words.
                if (told.IsExport && Instance.Export(told.Core) is Function f)
                {
                    int takes = told.Takes.Registers > 16 ? 1 : told.Takes.Registers,
                        gives = told.Gives == null ? 0 : 1;
                    if (
                        !Is(f.Signature, takes, gives)
                        || told.HasAfter && !Is(Instance.Function("cabi_post_" + told.Core).Signature, gives, 0)
                    )
                        throw new WasmTrap(TrapKind.Malformed, "the types in this module are damaged");
                }
        }

#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
        static void Check(Instance one, string all, bool isNeeded)
        {
            ComponentTasks.Check(one, all, isNeeded);
        }
#else
        static void Check(Instance one, string all, bool isNeeded)
        {
            foreach (string its in all.Split(','))
            {
                int at = its.LastIndexOf(' ');
                object found = one.Export(its.Substring(0, at));
                if ((isNeeded || found != null) && (found as Function)?.Signature != its.Substring(at + 1))
                    throw new WasmTrap(
                        TrapKind.Malformed,
                        "convert the component again: this version has another " + its
                    );
            }
        }
#endif

        static bool Is(string signature, int takes, int gives)
        {
            return signature.IndexOf(':') == takes && signature.Length - takes - 1 == gives;
        }

#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
        /// <summary>Goes on for about so many steps with what calls left behind that are done already, such as a task that still writes. Says whether nothing is left that could go on now. A call does this too while it runs.</summary>
        public bool Run(long steps)
        {
            if (tasks == null)
            {
                GoOn(null, steps);
                return top == null || IsWaiting;
            }
            Asks();
            tasks.Run(steps);
            return IsWaiting;
        }
#endif

        /// <summary>Runs a program for WASI 0.2 or 0.3: the function run of the interface wasi:cli/run. Gives the number that it ends with. A program runs once.</summary>
        public int RunProgram()
        {
            int code;
            try
            {
                code = Call(RunName) is Case one && one.Index == 1 ? 1 : 0;
            }
            catch (WasmTrap e) when (e.Kind == TrapKind.Exit)
            {
                code = e.Code;
            }
            services?.Flush();
            return code;
        }

        /// <summary>The function of a program, for <see cref="Begin"/>.</summary>
        public string RunName
        {
            get { return Has("wasi:cli/run@0.3.0#run") ? "wasi:cli/run@0.3.0#run" : "wasi:cli/run@0.2.0#run"; }
        }

        /// <summary>Lets go of a resource that a component gave to C#.</summary>
        public void Drop(ComponentResource resource)
        {
            if (resource.Of != this)
                throw new InvalidOperationException("a resource of another component");
            if (resource.IsGone || !resource.IsOwned)
                throw new InvalidOperationException("the resource is gone, or was only borrowed");
            if (resource.Lends > 0)
                throw new InvalidOperationException("the resource is lent to a call that runs");
            MustLive();
            resource.IsGone = true;
            Action end = () => Instance.Function("handle end").Call(resource.Type, resource.Thing);
#if !WASM_NO_PAUSE
            Enter(end);
#else
            Do(end);
#endif
        }

        internal int Keep(object thing, int kind)
        {
            int i = free;
            if (i != 0)
                free = next[i];
            else if ((i = used++) == things.Length)
            {
                // The component chooses how many there are. The lists and what is in them, as the loader counts it.
                store.Take(i * 100L, "handles");
                Array.Resize(ref things, i * 2);
                Array.Resize(ref next, i * 2);
                Array.Resize(ref kinds, i * 2);
            }
            things[i] = thing;
            kinds[i] = kind;
            next[i] = 0;
            return i;
        }

        internal void EndLoan(int i)
        {
            if (next[i] > 0)
                throw Values.Trap("a function of the game still has what was lent for a call that is over");
            Free(i);
        }

        void Free(int i)
        {
            things[i] = null;
            next[i] = free;
            free = i;
        }

        // The component says which one.
        int Check(int i, int kind)
        {
            if ((uint)i >= things.Length || things[i] == null || kinds[i] != kind)
                throw Values.Trap("no such resource of the game");
            return i;
        }

        // One that has to be gone after this.
        int CheckFree(int i, int kind)
        {
            if (next[Check(i, kind)] > 0)
                throw Values.Trap("the resource is lent to a function of the game that is not over");
            return i;
        }

        // A function of the game has it on loan, or is over.
        internal void Lend(int i, int more)
        {
            next[i] += more;
        }

        // for good: the component gives it back.
        internal object Thing(int i, int kind, bool forGood)
        {
            object thing = things[forGood ? CheckFree(i, kind) : Check(i, kind)];
            var loan = thing as Loan;
            if (forGood)
            {
                if (loan != null)
                    throw Values.Trap("the component gives away what was only lent to it");
                Free(i);
            }
            return loan == null ? thing : loan.Of;
        }
    }

#if !WASM_NO_PAUSE
    /// <summary>A call into a component that can stop in the middle and go on later, such as in the next frame. See <see cref="ComponentInstance.Begin"/>.</summary>
    public sealed class ComponentCall
    {
        readonly ComponentInstance one;
        readonly Values values;
        readonly object[] arguments;
        readonly Function function;

        // Without tasks: what runs, or null before it begins. The one that began before it. IsOver: it ended with an error or was stopped.
        internal Execution Code;
        internal ComponentCall Below;
        internal bool IsOver;
        bool isStopped;

        /// <summary>Whether it came to its end.</summary>
        public bool IsDone { get; private set; }

        /// <summary>What the function gave, when it is done.</summary>
        public object Result { get; private set; }

        /// <summary>Whether it cannot go on now, because the component waits for a function of C#, or for a stream that the game writes or reads.</summary>
        public bool IsWaiting
        {
            get
            {
#if !WASM_NO_ASYNC
                if (task != null)
                    return one.IsWaiting;
#endif
                return Code != null && one.IsWaiting;
            }
        }

        internal ComponentCall(ComponentInstance one, Told told, object[] arguments)
        {
            this.one = one;
            this.arguments = arguments;
            values = one.Of(told, one.Instance);
            function = one.Instance.Function(told.Core);
        }

        // Nothing stands in the middle of the module now, so it may ask for memory.
        internal void Start()
        {
            IsOver = true;
            one.Do(() => Code = values.LowerAll(arguments) is long[] registers ? function.Begin(registers) : null);
            if (Code == null)
                throw values.Wrong;
            IsOver = false;
        }

        internal void End()
        {
            IsOver = true;
            Code.Stop();
        }

        internal void Take()
        {
            Result = values.Take(Code.Result);
            IsDone = true;
        }
#if !WASM_NO_ASYNC

        readonly TaskCall task;

        // isHere: C# calls it in the middle of another call, so it runs now and to its end.
        internal ComponentCall(ComponentInstance one, Told told, object[] arguments, bool isHere)
        {
            this.one = one;
            values = one.Of(told, one.Instance);
            task = one.Tasks.New(told.Core, () => values.LowerAll(arguments));
            task.Came = at =>
            {
                task.Error = values.Wrong;
                Result = values.TakeAt(at);
            };
            task.IsLater = told.HasAfter;
            if (!isHere)
                one.Tasks.Begin(task);
            else
            {
                one.Tasks.Do(task, null);
                if (task.Error != null)
                    throw task.Error;
            }
        }
#endif

        /// <summary>Goes on for about so many steps, and says whether it is done.</summary>
        public bool Run(long steps)
        {
            if (IsDone)
                return true;
#if !WASM_NO_ASYNC
            if (task != null)
                return IsDone = one.Go(task, steps);
#endif
            if (IsOver)
                throw new InvalidOperationException(
                    isStopped ? "the call was stopped" : "the call ended with an exception"
                );
            return one.GoOn(this, steps);
        }

        /// <summary>Gives it up. When it did not begin yet, that is all. Else the component ends as after an error, with all its calls, and the store gets their memory back: nobody knows in the middle of what they stand.</summary>
        public void Stop()
        {
            if (IsDone || IsOver)
                return;
#if !WASM_NO_ASYNC
            if (task != null)
            {
                task.Stop();
                return;
            }
#endif
            if (Code != null)
                one.Stop();
            IsOver = isStopped = true;
        }

        /// <summary>Goes on for about so many milliseconds, and says whether it is done.</summary>
        public bool RunFor(double milliseconds)
        {
            var watch = Stopwatch.StartNew();
            while (!Run(20000))
                if (IsWaiting || watch.Elapsed.TotalMilliseconds >= milliseconds)
                    return false;
            return true;
        }
    }
#endif

#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
    /// <summary>
    /// C#'s end of a stream or a future of a component: one reads, or one writes. Nothing here waits. Ask again in the next frame, after the component had time to run.
    /// </summary>
    public sealed class ComponentStream
    {
        readonly ComponentInstance one;
        readonly Type type;
        readonly Values values;
        readonly bool reads;
        readonly Action go;

        // Whether the component may wait for this end, and so for the game.
        bool isOpen;

        // The end in the module, or 0 when that does not know it yet, or no more. other: the second one of a new pair that it does not know yet.
        int end;
        ComponentStream other;

        // What the game wants. isAsked: the module hears of it as soon as nothing stands in its middle. isOver: closed by the game, or given away. closes: the module has to hear that.
        bool isAsked,
            isOver,
            closes;
        int wanted;
        Array unsent;

        // What the other side has not taken or brought yet, and what the game does not know yet.
        bool isBusy,
            isClosed;
        int place,
            count;
        Array got;
        Exception wrong;

        internal ComponentStream(ComponentInstance one, Type type, int end, bool reads)
        {
            this.one = one;
            this.type = type;
            this.end = end;
            this.reads = reads;
            isOpen = true;
            one.Tasks.Open++;
            go = Go;
            values = new Values(one, new Told { Memory = one.RuntimeMemory, Realloc = -1 }, one.Instance);
        }

        internal static ComponentStream Pair(ComponentInstance one, Type type, out ComponentStream writer)
        {
            if (type == null || type.Kind != Values.Stream && type.Kind != Values.Future)
                throw new ArgumentException("the type there is no stream and no future");
            one.MustLive();
            writer = new ComponentStream(one, type, 0, false);
            return writer.other = new ComponentStream(one, type, 0, true) { other = writer };
        }

        void Leave()
        {
            if (isOpen)
                one.Tasks.Open--;
            isOpen = false;
        }

        void Make()
        {
            if (other == null)
                return;
            long both = one
                .Instance.Function("stream pair")
                .Call(type.ValueAt, type.Selector, type.Kind == Values.Future ? 1 : 0);
            ComponentStream reader = reads ? this : other,
                writer = reads ? other : this;
            reader.end = (int)both;
            writer.end = (int)(both >> 32);
            reader.other = writer.other = null;
        }

        /// <summary>Whether the other end is gone, or a future has its value. Nothing more comes or can be written.</summary>
        public bool IsClosed
        {
            get { return isOver && closes || isClosed && got == null; }
        }

        /// <summary>Whether what was written last has not been taken yet.</summary>
        public bool IsBusy
        {
            get
            {
                if (!isOver && (isBusy || unsent != null))
                    Look();
                return isBusy || unsent != null;
            }
        }

        bool IsFuture
        {
            get { return type.Kind == Values.Future; }
        }

        int Size
        {
            get { return type.Of[0] == null ? 0 : type.Of[0].Size; }
        }

        // Tells the module what the game wants, and hears what came: now or, when a call stands in the middle of the module, later.
        void Look()
        {
            if (!isAsked)
            {
                isAsked = true;
                one.Enter(go);
            }
            if (wrong == null)
                return;
            Exception e = wrong;
            wrong = null;
            throw e;
        }

        void Go()
        {
            isAsked = false;
            Make();
            if (end == 0)
                return;
            if (isBusy)
                Hear("stream event", end);
            if (!isBusy && !isClosed && unsent != null)
            {
                Array list = unsent;
                unsent = null;
                try
                {
                    count = list.Length;
                    place = type.Of[0] == null ? 0 : values.LowerSome(type.Of[0], list);
                    Hear("stream flow", end, place, count);
                }
                catch (Exception e) when (!(e is WasmTrap))
                {
                    // A list of another type. The game hears of it now, or when it uses the stream again.
                    wrong = e;
                }
            }
            if (!isBusy && !isClosed && wanted > 0)
            {
                count = IsFuture ? 1 : wanted;
                place = type.Of[0] == null ? 0 : values.Room(type.Of[0], count);
                Hear("stream flow", end, place, count);
            }
            if (isClosed)
                unsent = null;
            if (!closes)
                return;
            // The value of a future lies there until somebody takes it.
            if (IsFuture && !reads && !isClosed)
            {
                one.Again(go);
                return;
            }
            one.Instance.Function("stream end").Call(end);
            end = 0;
            Leave();
        }

        // What came of it. The component took some of what was written: the rest waits again.
        void Hear(string name, params long[] arguments)
        {
            // It cannot take more in between, for it does not run. So a third time is a module that no converter made, which would hold the game for ever.
            for (int turns = 0; ; turns++)
            {
                int what = (int)one.Instance.Function(name).Call(arguments);
                isBusy = what == -1;
                if (isBusy)
                    return;
                int n = IsFuture
                    ? what == 0
                        ? 1
                        : 0
                    : what >> 4;
                if ((uint)n > (uint)count || turns == 3)
                    throw Values.Trap("a stream of the component gives or takes more than there is");
                isClosed = IsFuture ? what < 2 : (what & 15) == 1;
                if (isClosed)
                    Leave();
                count -= n;
                if (reads)
                {
                    wanted = 0;
                    if (n > 0)
                        got = type.Of[0] == null ? new object[n] : values.LiftSome(type.Of[0], place, n);
                    return;
                }
                if (isClosed || count == 0)
                    return;
                place += n * Size;
                name = "stream flow";
                arguments = new long[] { end, place, count };
            }
        }

        void Need(bool toRead)
        {
            if (isOver)
                throw new InvalidOperationException("the stream was closed or given away");
            if (reads != toRead)
                throw new InvalidOperationException(toRead ? "this end writes" : "this end reads");
            one.MustLive();
        }

        /// <summary>What has come: a list of at most so many values, as byte[] for bytes, or of a future a list with its one value. Null when nothing is there yet.</summary>
        public Array Read(int most)
        {
            Need(true);
            if (got == null && !isClosed)
            {
                wanted = Math.Max(1, most);
                Look();
            }
            Array r = got;
            got = null;
            return r;
        }

        /// <summary>Writes a list of values, or for a future a list with its one value. Not while <see cref="IsBusy"/>: the component takes them when it wants to, and the list must not change before. False when nobody reads any more.</summary>
        public bool Write(Array list)
        {
            Need(false);
            if (IsBusy)
                throw new InvalidOperationException("the component has not taken the last values yet");
            if (isClosed)
                return false;
            if (IsFuture && list.Length != 1)
                throw new ArgumentException("a future has one value");
            unsent = list;
            Look();
            return !isClosed;
        }

        /// <summary>Says that nothing more is read or written. A future has to be written before, and ends when its value is taken.</summary>
        public void Close()
        {
            if (isOver)
                return;
            if (IsFuture && !reads && !isClosed && !isBusy && unsent == null)
                throw new InvalidOperationException("a future needs its value before it is closed");
            one.MustLive();
            isOver = closes = true;
            got = null;
            Look();
        }

        // To a component, whose call begins now.
        internal long Give(ComponentInstance to, int inst, Type wants)
        {
            long k = 0;
            if (to == one && !isOver && !isBusy && got == null && wanted == 0)
            {
                Make();
                k = one
                    .Instance.Function("stream give")
                    .Call(inst, end, wants.Selector, wants.Kind == Values.Future ? 1 : 0);
            }
            if (k == 0)
                throw new ArgumentException("not a stream or future of the type that the component wants, or not free");
            isOver = true;
            end = 0;
            Leave();
            return k;
        }
    }
#endif

    // An object of the game, or a resource of the component (At is 0 then), that a component has for one call. Or one of the game that a function of C# has.
    sealed class Loan
    {
        public object Of;
        public int At;
        public bool IsOver;
        public Loan Next;
    }

    // The values of one call, out of the module and into it: the canonical ABI. Where a value stands is a place in memory, or without one (registers is there) the number of a register.
    sealed class Values
    {
        // In the order of the converter.
        public const int Bool = 0,
            S8 = 1,
            U8 = 2,
            S16 = 3,
            U16 = 4,
            S32 = 5,
            U32 = 6,
            S64 = 7,
            U64 = 8,
            F32 = 9,
            F64 = 10,
            Char = 11,
            Text = 12,
            List = 14,
            Fixed = 15,
            Map = 16,
            Record = 17,
            Tuple = 18,
            Flags = 19,
            Variant = 20,
            Enum = 21,
            Option = 22,
            Result = 23,
            Own = 24,
            Borrow = 25,
            Stream = 26,
            Future = 27;

        // What the values of one call may take, for the module says how long they are.
        const long Most = 64 << 20;

        readonly ComponentInstance one;
        readonly Told told;
        readonly Instance instance;
        readonly Memory memory;
        readonly Global start;
        long taken;
        ComponentResource lent;

        // What is only lent to the component for this call, and what the component lends to a function of C#.
        Loan loans,
            held;

        public long Taken
        {
            get { return taken; }
        }

        public Values(ComponentInstance one, Told told, Instance instance)
        {
            this.one = one;
            this.told = told;
            this.instance = instance;
            memory = instance.Memory;
            if (told.Memory > 0)
                start = instance.Export("base " + told.Memory) as Global;
        }

        public static WasmTrap Trap(string why)
        {
            return new WasmTrap(TrapKind.Trap, why);
        }

        void Hold(long bytes)
        {
            taken += bytes;
            if (taken > Most)
                throw new WasmTrap(TrapKind.Limit, "too much memory: values of a component");
            // Outside of a call the game chose how often, and there is no fuel.
            if (instance.Store.IsBusy)
                instance.Store.Spend(bytes >> 4);
        }

        // ---- whole calls

        public object[] LiftAll(long[] registers)
        {
            return (object[])(
                told.Takes.Registers > told.Most ? LiftAt(told.Takes, registers[0]) : Lift(told.Takes, registers, 0)
            );
        }

        // What C# gives back to the component: the register, or into memory.
        public long Give(object result, int to)
        {
            if (told.Gives == null)
                return 0;
            if (told.HasPlace)
            {
                Within(to, told.Gives.Size, told.Gives.Align);
                Lower(told.Gives, result, null, to);
                return 0;
            }
            var r = new long[1];
            Lower(told.Gives, result, r, 0);
            return r[0];
        }

        // What was wrong with the arguments. That ends nothing but the call, which did not begin yet.
        public Exception Wrong;

        // Null when something is wrong.
        public long[] LowerAll(object[] arguments)
        {
            Type t = told.Takes;
            try
            {
                if (t.Registers <= 16)
                {
                    var r = new long[t.Registers];
                    Lower(t, arguments, r, 0);
                    return r;
                }
                int at = Allocate(t.Align, t.Size);
                Lower(t, arguments, null, at);
                return new long[] { at };
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                Wrong = e;
                EndLoans();
                return null;
            }
        }

        public void EndLoans()
        {
            taken = 0;
            for (; loans != null; loans = loans.Next)
                if (loans.At == 0)
                    ((ComponentResource)loans.Of).Lends--;
                else if (!loans.IsOver)
                    one.EndLoan(loans.At);
        }
#if !WASM_NO_PAUSE && !WASM_NO_ASYNC

        // The result of a task: its registers stand in memory, at a place that does not depend on the component.
        public object TakeAt(int at)
        {
            EndLoans();
            Type t = told.Gives;
            // 0: the call never began, because of its arguments.
            if (t == null || at == 0)
                return null;
            var r = new long[t.Registers > (told.IsAsync ? 16 : 1) ? 1 : t.Registers];
            for (int i = 0; i < r.Length; i++)
                r[i] = (uint)memory.ReadInt(at + i * 8) | (long)memory.ReadInt(at + i * 8 + 4) << 32;
            return r.Length < t.Registers ? LiftAt(t, r[0]) : Lift(t, r, 0);
        }
#endif

        public object Take(long result)
        {
            EndLoans();
            Type t = told.Gives;
            object r =
                t == null ? null
                : t.Registers > 1 ? LiftAt(t, result)
                : Lift(t, new[] { result }, 0);
            if (told.HasAfter)
            {
                Function after = instance.Function("cabi_post_" + told.Core);
                if (t == null)
                    after.Call();
                else
                    after.Call(result);
            }
            return r;
        }

        // The function of C# is over, and with it what was only lent to it.
        public void End()
        {
            for (; lent != null; lent = lent.Next)
                lent.IsGone = true;
            for (; held != null; held = held.Next)
                one.Lend(held.At, -1);
            taken = 0;
        }

        // ---- memory

        int Base
        {
            get { return start == null ? 0 : (int)start.Value; }
        }

        void Within(long at, long bytes, int align)
        {
            if ((at & align - 1) != 0)
                throw Trap("unaligned pointer");
            if ((uint)at + Base + bytes > (long)memory.Pages << 16)
                throw Trap("a place outside of memory");
        }

        int Allocate(int align, long bytes)
        {
            if (bytes > 1 << 28)
                throw new ArgumentException("a value of more than 256 MB");
            int at = (int)
                instance
                    .Function(
                        told.Realloc == 0 ? "cabi_realloc"
                        : told.Realloc < 0 ? "stream room"
                        : "realloc " + told.Realloc
                    )
                    .Call(0, 0, align, bytes);
            Within(at, bytes, align);
            return at;
        }

        long Get(long[] registers, int at, int bytes)
        {
            if (registers != null)
                return registers[at];
            long x = 0;
            int shift = 0;
            // No index: Mono's library cannot compile it.
            foreach (byte one in memory.Read(Base + at, bytes))
            {
                x |= (long)one << shift;
                shift += 8;
            }
            return x;
        }

        void Put(long[] registers, int at, int bytes, long x)
        {
            if (registers != null)
            {
                registers[at] = x;
                return;
            }
            if (bytes < 4)
                memory.Write(Base + at, bytes == 1 ? new[] { (byte)x } : new[] { (byte)x, (byte)(x >> 8) });
            else
                memory.WriteInt(Base + at, (int)x);
            if (bytes == 8)
                memory.WriteInt(Base + at + 4, (int)(x >> 32));
        }

#if !WASM_NO_PAUSE && !WASM_NO_ASYNC

        // The values of a stream, in the memory of the module that keeps them.
        public int Room(Type t, int count)
        {
            taken = 0;
            Hold((long)count * t.Size);
            return Allocate(t.Align, (long)count * t.Size);
        }

        public Array LiftSome(Type t, int at, int count)
        {
            return (Array)LiftList(t, at, count);
        }

        public int LowerSome(Type t, Array list)
        {
            int at = Room(t, list.Length);
            LowerMany(t, list, null, at);
            return at;
        }
#endif

        // ---- out of the module

        object LiftAt(Type t, long at)
        {
            Within(at, t.Size, t.Align);
            return Lift(t, null, (int)at);
        }

        object[] LiftMany(Type t, long[] r, int at, int count)
        {
            Hold(count * 40L);
            var all = new object[count];
            for (int i = 0; i < count; i++)
                all[i] = Lift(t, r, at + i * (r == null ? t.Size : t.Registers));
            return all;
        }

        object LiftList(Type t, int at, int count)
        {
            if (t.Kind == Bool || t.Kind >= Char)
                return LiftMany(t, null, at, count);
            Hold((long)count * t.Size);
            byte[] bytes = memory.Read(Base + at, count * t.Size).ToArray();
            if (t.Kind == U8)
                return bytes;
            Array all = Numbers(t.Kind, count);
            Buffer.BlockCopy(bytes, 0, all, 0, bytes.Length);
            return all;
        }

        static Array Numbers(int kind, int count)
        {
            return kind == S8 ? new sbyte[count]
                : kind == S16 ? new short[count]
                : kind == U16 ? new ushort[count]
                : kind == S32 ? new int[count]
                : kind == U32 ? new uint[count]
                : kind == S64 ? new long[count]
                : kind == U64 ? new ulong[count]
                : kind == F32 ? (Array)new float[count]
                : new double[count];
        }

        object Lift(Type t, long[] r, int at)
        {
            switch (t.Kind)
            {
                case Bool:
                    return (r == null ? Get(null, at, 1) : (int)r[at]) != 0;
                case S8:
                    return (sbyte)Get(r, at, 1);
                case U8:
                    return (byte)Get(r, at, 1);
                case S16:
                    return (short)Get(r, at, 2);
                case U16:
                    return (ushort)Get(r, at, 2);
                case S32:
                    return (int)Get(r, at, 4);
                case U32:
                    return (uint)Get(r, at, 4);
                case S64:
                    return Get(r, at, 8);
                case U64:
                    return (ulong)Get(r, at, 8);
                case F32:
                    return Bits.Float((int)Get(r, at, 4));
                case F64:
                    return Bits.Double(Get(r, at, 8));
                case Char:
                {
                    uint c = (uint)Get(r, at, 4);
                    if (c > 0x10FFFF || c >> 11 == 0x1B)
                        throw Trap("a value of the component is no character");
                    return (int)c;
                }
                case Text:
                    return LiftText((int)Get(r, at, 4), (uint)Get(r, r == null ? at + 4 : at + 1, 4));
                case List:
                case Map:
                {
                    Type its = t.Of[0];
                    int place = (int)Get(r, at, 4);
                    uint count = (uint)Get(r, r == null ? at + 4 : at + 1, 4);
                    Within(place, (long)count * its.Size, its.Align);
                    if (count > Most)
                        Hold(count);
                    return LiftList(its, place, (int)count);
                }
                case Fixed:
                    if (r == null)
                        return LiftList(t.Of[0], at, t.ValueAt);
                    object[] some = LiftMany(t.Of[0], r, at, t.ValueAt);
                    if (t.Of[0].Kind == Bool || t.Of[0].Kind >= Char)
                        return some;
                    Array numbers = t.Of[0].Kind == U8 ? new byte[some.Length] : Numbers(t.Of[0].Kind, some.Length);
                    for (int i = 0; i < some.Length; i++)
                        numbers.SetValue(some[i], i);
                    return numbers;
                case Record:
                case Tuple:
                {
                    Hold(t.Of.Length * 30L);
                    var all = new object[t.Of.Length];
                    for (int i = 0, register = at; i < all.Length; register += t.Of[i++].Registers)
                        all[i] = Lift(t.Of[i], r, r == null ? at + t.At[i] : register);
                    return all;
                }
                case Flags:
                    return (uint)Get(r, at, t.Size) & uint.MaxValue >> 32 - t.Names.Length;
                case Own:
                case Borrow:
                    return LiftHandle(t, (int)Get(r, at, 4));
#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
                case Stream:
                case Future:
                    return new ComponentStream(
                        one,
                        t,
                        (int)
                            instance
                                .Function("stream take")
                                .Call(told.Inst, (int)Get(r, at, 4), t.Selector, t.Kind == Future ? 1 : 0),
                        true
                    );
#endif
                default:
                {
                    uint which = (uint)Get(r, at, t.Selector);
                    if (which >= (t.Of.Length > 0 ? t.Of.Length : t.Names.Length))
                        throw Trap("invalid variant discriminant");
                    Type its = t.Of.Length > 0 ? t.Of[which] : null;
                    object value = its == null ? null : Lift(its, r, r == null ? at + t.ValueAt : at + 1);
                    Hold(40);
                    return IsShort(t)
                        ? value
                        : new Case(
                            (int)which,
                            value,
                            t.Names.Length > 0 ? t.Names[which]
                                : t.Kind == Option
                                    ? which == 0 ? "none"
                                        : "some"
                                : which == 0 ? "ok"
                                : "error"
                        );
                }
            }
        }

        // An option is the value or null, unless that could mean two things.
        static bool IsShort(Type t)
        {
            return t.Kind == Option && t.Of[1].Kind != Option;
        }

        string LiftText(int at, uint length)
        {
            bool isUtf16 = told.Encoding == 1;
            if (told.Encoding == 2 && length >> 31 != 0)
            {
                isUtf16 = true;
                length &= 0x7FFFFFFF;
            }
            Within(at, isUtf16 ? length * 2L : length, told.Encoding == 0 ? 1 : 2);
            Hold(length * 2L);
            ReadOnlySpan<byte> bytes = memory.Read(Base + at, (int)(isUtf16 ? length * 2 : length));
            if (told.Encoding != 0)
            {
                var all = new char[length];
                int i = 0;
                foreach (byte one in bytes)
                {
                    all[isUtf16 ? i / 2 : i] |= (char)(isUtf16 && (i & 1) == 1 ? one << 8 : one);
                    i++;
                }
                return new string(all);
            }
            try
            {
                return new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (ArgumentException)
            {
                throw Trap("invalid utf-8 sequence");
            }
        }

        // t.ValueAt: which resource.
        object LiftHandle(Type t, int k)
        {
            Resource its = one.Resources[t.ValueAt];
            int thing = its.IsPlain
                ? k
                : (int)instance.Function(t.Kind == Own ? "handle take" : "handle thing").Call(told.Inst, t.ValueAt, k);
            // What the component gives back for good is no end of it: the game has it now.
            if (its.IsGames)
            {
                object what = one.Thing(thing, t.ValueAt, t.Kind == Own);
                if (t.Kind == Borrow)
                {
                    held = new Loan { At = thing, Next = held };
                    one.Lend(thing, 1);
                }
                return what;
            }
            var r = new ComponentResource
            {
                Of = one,
                Type = t.ValueAt,
                Thing = thing,
                IsOwned = t.Kind == Own,
            };
            if (!r.IsOwned)
            {
                r.Next = lent;
                lent = r;
            }
            return r;
        }

        // ---- into the module

        static ArgumentException Not(string what, object v)
        {
            return new ArgumentException(
                "the component wants " + what + " and got " + (v == null ? "null" : v.GetType().Name)
            );
        }

        static long Whole(object v)
        {
            return v is ulong x ? (long)x
                : v is char c ? c
                : v is IConvertible one && !(v is string || v is bool || v is float || v is double) ? one.ToInt64(null)
                : throw Not("a whole number", v);
        }

        void LowerMany(Type t, object v, long[] r, int at)
        {
            if (v is byte[] bytes && t.Kind == U8 && r == null)
            {
                memory.Write(Base + at, bytes);
                return;
            }
            var all = v as Array;
            if (r == null && t.Kind > Bool && t.Kind < Char && !(v is object[]))
            {
                if (Buffer.ByteLength(all) != all.Length * t.Size)
                    throw Not("a list of other numbers", v);
                bytes = new byte[all.Length * t.Size];
                Buffer.BlockCopy(all, 0, bytes, 0, bytes.Length);
                memory.Write(Base + at, bytes);
                return;
            }
            for (int i = 0; i < all.Length; i++)
                Lower(t, all.GetValue(i), r, at + i * (r == null ? t.Size : t.Registers));
        }

        void Lower(Type t, object v, long[] r, int at)
        {
            switch (t.Kind)
            {
                case Bool:
                    Put(r, at, 1, (v is bool yes ? yes : throw Not("a bool", v)) ? 1 : 0);
                    break;
                case S8:
                case U8:
                case S16:
                case U16:
                case S32:
                case U32:
                case S64:
                case U64:
                {
                    long x = Whole(v);
                    // Each second one has no sign.
                    int bits = t.Size * 8 - (t.Kind & 1);
                    if (t.Size < 8 && x >> bits != 0 && (x >> bits != -1 || (t.Kind & 1) == 0))
                        throw new ArgumentException(x + " is too large for the type in the interface");
                    Put(r, at, t.Size, x);
                    break;
                }
                case F32:
                    Put(
                        r,
                        at,
                        4,
                        (uint)
                            Bits.Of(
                                v is float f ? f
                                : v is double d ? (float)d
                                : Whole(v)
                            )
                    );
                    break;
                case F64:
                    Put(
                        r,
                        at,
                        8,
                        Bits.Of(
                            v is double g ? g
                            : v is float h ? h
                            : Whole(v)
                        )
                    );
                    break;
                case Char:
                {
                    long c = Whole(v);
                    if ((ulong)c > 0x10FFFF || c >> 11 == 0x1B)
                        throw new ArgumentException(c + " is no character");
                    Put(r, at, 4, c);
                    break;
                }
                case Text:
                {
                    byte[] bytes = Bytes(v as string ?? throw Not("a string", v), out long length);
                    int place = Allocate(told.Encoding == 0 ? 1 : 2, bytes.Length);
                    memory.Write(Base + place, bytes);
                    Put(r, at, 4, place);
                    Put(r, r == null ? at + 4 : at + 1, 4, length);
                    break;
                }
                case List:
                case Map:
                {
                    int count = (v as Array ?? throw Not("an array", v)).Length;
                    int place = Allocate(t.Of[0].Align, (long)count * t.Of[0].Size);
                    LowerMany(t.Of[0], v, null, place);
                    Put(r, at, 4, place);
                    Put(r, r == null ? at + 4 : at + 1, 4, count);
                    break;
                }
                case Fixed:
                    if ((v as Array ?? throw Not("an array", v)).Length != t.ValueAt)
                        throw new ArgumentException("the list has " + t.ValueAt + " elements");
                    LowerMany(t.Of[0], v, r, at);
                    break;
                case Record:
                case Tuple:
                {
                    object[] all = v as object[] ?? (t.Of.Length == 0 ? new object[0] : throw Not("an object[]", v));
                    if (all.Length != t.Of.Length)
                        throw new ArgumentException(
                            "the component wants " + t.Of.Length + " values and got " + all.Length
                        );
                    for (int i = 0, register = at; i < all.Length; register += t.Of[i++].Registers)
                        Lower(t.Of[i], all[i], r, r == null ? at + t.At[i] : register);
                    break;
                }
                case Flags:
                {
                    long bits = 0;
                    if (v is string[] names)
                        foreach (string name in names)
                            bits |= 1L << Named(t, name);
                    else
                        bits = Whole(v);
                    if (bits >> t.Names.Length != 0)
                        throw new ArgumentException("more flags than the type has");
                    Put(r, at, t.Size, bits);
                    break;
                }
                case Own:
                case Borrow:
                    Put(r, at, 4, LowerHandle(t, v));
                    break;
#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
                case Stream:
                case Future:
                    Put(r, at, 4, (v as ComponentStream ?? throw Not("a ComponentStream", v)).Give(one, told.Inst, t));
                    break;
#endif
                default:
                {
                    Case c =
                        IsShort(t) ? new Case(v == null ? 0 : 1, v)
                        : v is int k ? new Case(k)
                        : v as Case ?? throw Not("a Case", v);
                    int which = c.Index < 0 ? Named(t, c.Name) : c.Index;
                    if ((uint)which >= (t.Of.Length > 0 ? t.Of.Length : t.Names.Length))
                        throw new ArgumentException("the type has no case " + c);
                    Put(r, at, t.Selector, which);
                    if (t.Of.Length > 0 && t.Of[which] != null)
                        Lower(t.Of[which], c.Value, r, r == null ? at + t.ValueAt : at + 1);
                    break;
                }
            }
        }

        static int Named(Type t, string name)
        {
            int i =
                t.Names.Length > 0 ? Array.IndexOf(t.Names, name)
                : name == "ok" || name == "none" ? 0
                : name == "error" || name == "some" ? 1
                : -1;
            return i >= 0 ? i : throw new ArgumentException("the type has nothing with the name " + name);
        }

        byte[] Bytes(string s, out long length)
        {
            byte[] b;
            if (told.Encoding == 0)
            {
                b = Encoding.UTF8.GetBytes(s);
                length = b.Length;
                return b;
            }
            bool isSmall = told.Encoding == 2;
            foreach (char c in s)
                isSmall &= c < 256;
            b = new byte[isSmall ? s.Length : s.Length * 2];
            for (int i = 0; i < s.Length; i++)
                if (isSmall)
                    b[i] = (byte)s[i];
                else
                {
                    b[i * 2] = (byte)s[i];
                    b[i * 2 + 1] = (byte)(s[i] >> 8);
                }
            length = told.Encoding == 2 && !isSmall ? (uint)s.Length | 0x80000000L : s.Length;
            return b;
        }

        long LowerHandle(Type t, object v)
        {
            Resource its = one.Resources[t.ValueAt];
            int thing;
            if (its.IsGames)
            {
                if (v == null)
                    throw Not("an object", v);
                if (t.Kind == Own)
                    thing = one.Keep(v, t.ValueAt);
                else
                {
                    loans = new Loan { Of = v, Next = loans };
                    thing = loans.At = one.Keep(loans, t.ValueAt);
                }
                if (its.IsPlain)
                    return thing;
            }
            else
            {
                ComponentResource given = v as ComponentResource ?? throw Not("a resource", v);
                // Its number means something else in another component.
                if (given.Of != one)
                    throw new ArgumentException("a resource of another component");
                if (given.Type != t.ValueAt || given.IsGone || t.Kind == Own && !given.IsOwned)
                    throw new ArgumentException("a resource of another type, or one that is gone or only borrowed");
                if (t.Kind == Own && given.Lends > 0)
                    throw new ArgumentException("the resource is lent to a call that runs");
                given.IsGone = t.Kind == Own;
                if (t.Kind == Borrow)
                {
                    loans = new Loan { Of = given, Next = loans };
                    given.Lends++;
                }
                thing = given.Thing;
                if (t.Kind == Borrow && its.Home == told.Inst)
                    return thing;
            }
            return instance.Function(t.Kind == Own ? "handle give" : "handle lend").Call(told.Inst, t.ValueAt, thing);
        }
    }
}
