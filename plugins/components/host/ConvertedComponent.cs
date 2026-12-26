// The game's side of a component that ComponentConverter.cs or join.mjs made a module of. It has the names of the loader for components (WASM_COMPONENTS), in a namespace of its own: a game takes one of the two.
using System;
using System.Collections.Generic;
using System.Text;
#if !WASM_NO_PAUSE
using System.Diagnostics;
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
        internal int Type,
            Thing;

        // Gone, or only lent for a call that is over.
        internal bool IsGone;

        /// <summary>Whether it belongs to C# now. A borrowed one is only good until the function returns that got it.</summary>
        public bool IsOwned { get; internal set; }
    }

    /// <summary>What a function of C# sees of a call that a component makes.</summary>
    public sealed class HostCall
    {
        /// <summary>The arguments: bool, byte to ulong, float, double, a char as int, string, byte[] and other arrays of numbers, object[] for any other list, for a record and a tuple, <see cref="Case"/>, null or the value for an option, uint for flags, <see cref="ComponentResource"/> or your own object for a resource.</summary>
        public object[] Arguments { get; internal set; }
        internal Store Store;

        /// <summary>Takes fuel for work whose size the component chose.</summary>
        public void Spend(long steps)
        {
            if (steps < 0 || (Store.Fuel -= steps) < 0)
                throw new WasmTrap(TrapKind.Limit, "out of fuel");
        }

#if !WASM_NO_PAUSE
        internal bool IsLater;
        internal volatile bool IsDone;
        internal object Result;
        internal Action Goes;

        /// <summary>Whether the component does not want the result any more.</summary>
        public bool IsCancelled { get; internal set; }
        internal HostCall Next;
#endif
#if WASM_STACKS
        internal ComponentInstance One;
        internal Type Gives;
        internal int Task;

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
            Inst,
            Words;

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
                };
                Text();
                Text();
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
                    Words = Number(),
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

        // The objects of the game that components hold as a resource, by their number. A free place has the number of the next one.
        object[] things = new object[8];
        int[] next = new int[8];
        int free,
            used = 1;
#if !WASM_NO_PAUSE

        // The calls of C# functions that give their results later. Without tasks there is one at most.
        internal HostCall Waits;

        void Wait(HostCall call)
        {
            call.Next = Waits;
            Waits = call;
        }

        // Goes on with those whose results are there.
        internal void Answer()
        {
            HostCall one = Waits,
                next;
            Waits = null;
            for (; one != null; one = next)
            {
                next = one.Next;
                if (one.IsDone)
                    one.Goes();
                else
                    Wait(one);
            }
        }
#endif
#if WASM_STACKS

        // When a component has functions that are async, each call is a task with a stack of its own. The first stack is a function of the module that resumes the others and never ends.
        readonly Stacks stacks;
        Execution tasks;
        Pending idle;
        bool isOver,
            isRunning,
            stands;
        ComponentCall open,
            last;
        internal bool IsIdle
        {
            get { return idle != null && stands; }
        }

        long Returned(Call c)
        {
            ComponentCall before = null;
            for (ComponentCall one = open; one != null; before = one, one = one.Next)
                if (one.Task == c.Int(0))
                {
                    if (before == null)
                        open = one.Next;
                    else
                        before.Next = one.Next;
                    one.Come(c.Int(1));
                    last = one;
                    return 0;
                }
            throw Values.Trap("no such call");
        }

        long Idle(Call c)
        {
            if (c.Int(0) == 0 && open != null)
                throw Values.Trap("deadlock detected: event loop cannot make further progress");
            idle = c.Wait();
            stands = c.Int(0) != 2;
            // What a function calls after its result was read is over too.
            if (!stands && last != null)
                last.IsDone = true;
            return 0;
        }

        // A stream was used, so somebody may be able to go on.
        internal void Touch()
        {
            MustLive();
            stands = false;
        }

        /// <summary>The two ends of a new stream or future for a parameter of a function: call it with what this gives, and write into <paramref name="writer"/>.</summary>
        /// <param name="parameter">Which one, from 0 on.</param>
        public ComponentStream Stream(string name, int parameter, out ComponentStream writer)
        {
            return ComponentStream.Pair(this, (Find(name) ?? throw Missing(name)).Takes.Of[parameter], out writer);
        }

        internal void Go(long steps)
        {
            MustLive();
            isOver = isRunning = true;
            Answer();
            tasks = tasks ?? Instance.Function("tasks").Begin();
            Pending was = idle;
            idle = null;
            was?.Done();
            try
            {
                stacks.Run(tasks, steps);
            }
            catch (Exception)
            {
                isRunning = false;
                throw;
            }
            isOver = isRunning = false;
        }

        void MustLive()
        {
            if (isOver && !isRunning)
                throw Values.Trap("cannot enter component instance: an error stopped the components of this store");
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
            : this(component, imports, services?.AddTo(new Imports()), store) { }

        /// <param name="raw">What plugins need, such as Services.AddTo gives. This adds to it.</param>
        public ComponentInstance(ComponentModule component, ComponentImports imports, Imports raw, Store store = null)
        {
            raw = raw ?? new Imports();
            imports = imports ?? new ComponentImports();
            Resources = component.Resources;
            RuntimeMemory = component.RuntimeMemory;
            functions = component.Functions;
            Instance one = null;
#if WASM_STACKS
            if (Array.IndexOf(component.Module.ExportNames, "tasks") >= 0)
            {
                stacks = new Stacks();
                stacks.AddTo(raw);
                raw.Add("component", "returned", "iii:", Returned);
                raw.Add("component", "idle", "i:", Idle);
                raw.Add("component", "cancelled", "i:", c =>
                {
                    for (HostCall wait = Waits; wait != null; wait = wait.Next)
                        wait.IsCancelled |= wait.Task == c.Int(0);
                    return 0;
                });
            }
#else
            if (Array.IndexOf(component.Module.ExportNames, "tasks") >= 0)
                throw new WasmTrap(
                    TrapKind.Unlinkable,
                    "the component has async functions, and this build of the engine has no stacks for them"
                );
#endif
            foreach (Told told in functions)
            {
                if (told.IsExport)
                    continue;
                imports.Items.TryGetValue(told.Key, out object found);
                if (told.Name.StartsWith("[resource-drop]", StringComparison.Ordinal))
                    raw.Add(told.Interface, told.Core, null, c =>
                    {
                        object thing = things[Check(c.Int(0))];
                        Free(c.Int(0));
                        // The end of what was only lent is no end for the game.
                        if (thing is Loan loan)
                            loan.IsOver = true;
                        else
                            (found as Action<object>)?.Invoke(thing);
                        return 0;
                    });
                else if (found is Func<HostCall, object> f)
                    raw.Add(told.Interface, told.Core, null, c => FromComponent(told, f, c));
                else if (imports.MissingFunctionsTrap)
                    raw.Add(told.Interface, told.Core, null, c =>
                        throw Values.Trap("nothing gives the function " + told.Interface + "#" + told.Name)
                    );
                else
                    throw new WasmTrap(TrapKind.Unlinkable, "unknown import: " + told.Interface + "#" + told.Name);
            }
            // Its start functions may call C# already, before the constructor is through.
            Instance = one = new Instance(component.Module, raw, store);
        }

        Values Of(Told told, Instance caller)
        {
            return new Values(this, told, Instance ?? caller);
        }

        int deep;

        long FromComponent(Told told, Func<HostCall, object> f, Call c)
        {
            Values v = Of(told, c.Caller);
            int count = told.Takes.Registers > told.Most ? 1 : told.Takes.Registers;
            var registers = new long[Math.Max(1, count)];
            for (int i = 0; i < count; i++)
                registers[i] = c.Long(i);
            int to = told.HasPlace ? c.Int(count) : 0;
            var call = new HostCall { Arguments = v.LiftAll(registers), Store = c.Caller.Store };
#if WASM_STACKS
            call.One = this;
            call.Gives = told.Gives;
            if (told.IsAsync)
                call.Task = (int)c.Caller.Function("task which").Call();
#endif
            // A turn from C# into the component and back takes 1 to 3 KB of the thread's stack, more than Limits.Nesting counts for it.
            if (deep == 62)
                throw new WasmTrap(TrapKind.Limit, "C# and components call each other too deep");
            deep++;
            object result;
            try
            {
                result = f(call);
            }
            finally
            {
                deep--;
            }
#if !WASM_NO_PAUSE
            if (call.IsLater)
            {
                Pending pending = c.Wait();
                Wait(call);
                call.Goes = () =>
                {
                    v.End();
                    // Nobody looks at the place of a result that nobody wants.
                    long r = call.IsCancelled ? 0 : v.Give(call.Result, to);
                    if (told.Gives == null || told.HasPlace)
                        pending.Done();
                    else
                        pending.Done(r);
                };
                return 0;
            }
#endif
            v.End();
            return v.Give(result, to);
        }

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
#if WASM_STACKS
            if (stacks != null)
            {
                ComponentCall one = Begin(name, arguments, isRunning);
                if (one.IsDone || isRunning || one.Run(Instance.Store.Fuel))
                    return one.Result;
                throw IsIdle
                    ? new InvalidOperationException("the component waits for a function of C#: call it with Begin")
                    : (Exception)new WasmTrap(TrapKind.Limit, "out of fuel");
            }
#endif
            Values v = Start(name, out Function f);
            return v.Take(f.Call(v.LowerAll(arguments)));
        }

#if !WASM_NO_PAUSE
        /// <summary>A call that can take many frames. Nothing runs before <see cref="ComponentCall.Run"/>. One that began later has to end first.</summary>
        public ComponentCall Begin(string name, params object[] arguments)
        {
#if WASM_STACKS
            return Begin(name, arguments, false);
        }

        // isHere: C# calls it in the middle of another call, so it runs now and to its end.
        ComponentCall Begin(string name, object[] arguments, bool isHere)
        {
            if (stacks != null)
            {
                MustLive();
                Told told = Find(name) ?? throw Missing(name);
                Values its = Of(told, Instance);
                var call = open = new ComponentCall(this, its, its.New()) { Next = open };
                its.Begin(call.Task, arguments, isHere);
                return call;
            }
#endif
            Values v = Start(name, out Function f);
            return new ComponentCall(this, v, f.Begin(v.LowerAll(arguments)));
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
            string own = f.Signature;
            int takes = told.Takes.Registers > 16 ? 1 : told.Takes.Registers;
            if (own.IndexOf(':') != takes || own.Length - takes - 1 != (told.Gives == null ? 0 : 1))
                throw new WasmTrap(TrapKind.Malformed, "the types in this module are damaged");
            return Of(told, Instance);
        }

#if WASM_STACKS
        /// <summary>Goes on for about so many steps with what calls left behind that are done already, such as a task that still writes. Says whether nothing is left that could go on now. A call does this too while it runs.</summary>
        public bool Run(long steps)
        {
            if (stacks != null)
                Go(steps);
            return stacks == null || IsIdle;
        }
#endif

        /// <summary>Runs a program for WASI 0.2 or 0.3: the function run of the interface wasi:cli/run. Gives the number that it ends with. A program runs once.</summary>
        public int RunProgram()
        {
            try
            {
                return Call(RunName) is Case one && one.Index == 1 ? 1 : 0;
            }
            catch (WasmTrap e) when (e.Kind == TrapKind.Exit)
            {
                return e.Code;
            }
        }

        /// <summary>The function of a program, for <see cref="Begin"/>.</summary>
        public string RunName
        {
            get { return Has("wasi:cli/run@0.3.0#run") ? "wasi:cli/run@0.3.0#run" : "wasi:cli/run@0.2.0#run"; }
        }

        /// <summary>Lets go of a resource that a component gave to C#.</summary>
        public void Drop(ComponentResource resource)
        {
            if (resource.IsGone || !resource.IsOwned)
                throw new InvalidOperationException("the resource is gone, or was only borrowed");
            resource.IsGone = true;
            Instance.Function("handle end").Call(resource.Type, resource.Thing);
        }

        internal int Keep(object thing)
        {
            int i = free;
            if (i != 0)
                free = next[i];
            else if ((i = used++) == things.Length)
            {
                Array.Resize(ref things, i * 2);
                Array.Resize(ref next, i * 2);
            }
            things[i] = thing;
            return i;
        }

        internal void Free(int i)
        {
            things[i] = null;
            next[i] = free;
            free = i;
        }

        // The component says which one.
        int Check(int i)
        {
            if ((uint)i >= things.Length || things[i] == null)
                throw Values.Trap("no such resource of the game");
            return i;
        }

        // for good: the component gives it back.
        internal object Thing(int i, bool forGood)
        {
            object thing = things[Check(i)];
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
        readonly Execution run;

        /// <summary>Whether it came to its end.</summary>
        public bool IsDone { get; internal set; }

        /// <summary>What the function gave, when it is done.</summary>
        public object Result { get; private set; }

        /// <summary>Whether it cannot go on now, because the component waits for a function of C#.</summary>
        public bool IsWaiting
        {
            get
            {
#if WASM_STACKS
                if (Task != 0 && !one.IsIdle)
                    return false;
#endif
                for (HostCall wait = one.Waits; wait != null; wait = wait.Next)
                    if (wait.IsDone)
                        return false;
#if WASM_STACKS
                if (Task != 0)
                    return true;
#endif
                return run.IsWaiting;
            }
        }

        internal ComponentCall(ComponentInstance one, Values values, Execution run)
        {
            this.one = one;
            this.values = values;
            this.run = run;
        }
#if WASM_STACKS

        // Its number in the module. 0: it is no task.
        internal readonly int Task;
        internal ComponentCall Next;

        internal ComponentCall(ComponentInstance one, Values values, int task)
        {
            this.one = one;
            this.values = values;
            Task = task;
        }

        internal void Come(int registers)
        {
            Result = registers == 0 ? null : values.TakeAt(registers);
            IsDone = !values.HasAfter;
        }
#endif

        /// <summary>Goes on for about so many steps, and says whether it is done.</summary>
        public bool Run(long steps)
        {
            if (IsDone)
                return true;
#if WASM_STACKS
            if (Task != 0)
            {
                one.Go(steps);
                return IsDone;
            }
#endif
            if (IsWaiting)
                return false;
            one.Answer();
            if (!run.Run(steps))
                return false;
            Result = values.Take(run.Result);
            return IsDone = true;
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

#if WASM_STACKS
    /// <summary>
    /// C#'s end of a stream or a future of a component: one reads, or one writes. Nothing here waits. Ask again in the next frame, after the component had time to run.
    /// </summary>
    public sealed class ComponentStream
    {
        readonly ComponentInstance one;
        readonly Type type;
        readonly Values values;
        readonly bool reads;

        // The end in the module, or 0 when it was closed or given away.
        int end;

        // What the other side has not taken or brought yet.
        bool isBusy;
        int place,
            count;

        internal ComponentStream(ComponentInstance one, Type type, int end, bool reads)
        {
            this.one = one;
            this.type = type;
            this.end = end;
            this.reads = reads;
            values = new Values(one, new Told { Memory = one.RuntimeMemory, Realloc = -1 }, one.Instance);
        }

        internal static ComponentStream Pair(ComponentInstance one, Type type, out ComponentStream writer)
        {
            if (type == null || type.Kind != Values.Stream && type.Kind != Values.Future)
                throw new ArgumentException("the type there is no stream and no future");
            long both = one
                .Instance.Function("stream pair")
                .Call(type.ValueAt, type.Selector, type.Kind == Values.Future ? 1 : 0);
            writer = new ComponentStream(one, type, (int)(both >> 32), false);
            return new ComponentStream(one, type, (int)both, true);
        }

        /// <summary>Whether the other end is gone, or a future has its value. Nothing more comes or can be written.</summary>
        public bool IsClosed { get; private set; }

        /// <summary>Whether what was written last has not been taken yet.</summary>
        public bool IsBusy
        {
            get
            {
                if (isBusy)
                    Hear("stream event", end);
                return isBusy;
            }
        }

        bool IsFuture
        {
            get { return type.Kind == Values.Future; }
        }

        // What came of it, now or later. Gives how many values went over.
        int Hear(string name, params long[] arguments)
        {
            int all = 0;
            while (true)
            {
                int what = (int)one.Instance.Function(name).Call(arguments);
                isBusy = what == -1;
                if (isBusy)
                    return all;
                int n = IsFuture
                    ? what == 0
                        ? 1
                        : 0
                    : what >> 4;
                all += n;
                IsClosed = IsFuture ? what < 2 : (what & 15) == 1;
                count -= n;
                // The component took some of what was written: the rest waits again.
                if (reads || IsClosed || count == 0)
                    return all;
                place += n * Size;
                name = "stream flow";
                arguments = new long[] { end, place, count };
            }
        }

        int Size
        {
            get { return type.Of[0] == null ? 0 : type.Of[0].Size; }
        }

        void Need(bool toRead)
        {
            if (end == 0)
                throw new InvalidOperationException("the stream was closed or given away");
            if (reads != toRead)
                throw new InvalidOperationException(toRead ? "this end writes" : "this end reads");
            one.Touch();
        }

        /// <summary>What has come: a list of at most so many values, as byte[] for bytes, or of a future a list with its one value. Null when nothing is there yet.</summary>
        public Array Read(int most)
        {
            Need(true);
            int came = 0;
            if (isBusy)
                came = Hear("stream event", end);
            if (came == 0 && !isBusy && !IsClosed)
            {
                count = IsFuture ? 1 : most;
                place = type.Of[0] == null ? 0 : values.Room(type.Of[0], count);
                came = Hear("stream flow", end, place, count);
            }
            return came == 0 ? null
                : type.Of[0] == null ? new object[came]
                : values.LiftSome(type.Of[0], place, came);
        }

        /// <summary>Writes a list of values, or for a future a list with its one value. Not while <see cref="IsBusy"/>: the component takes them when it wants to. False when nobody reads any more.</summary>
        public bool Write(Array list)
        {
            Need(false);
            if (IsBusy)
                throw new InvalidOperationException("the component has not taken the last values yet");
            if (IsClosed)
                return false;
            if (IsFuture && list.Length != 1)
                throw new ArgumentException("a future has one value");
            count = list.Length;
            place = type.Of[0] == null ? 0 : values.LowerSome(type.Of[0], list);
            Hear("stream flow", end, place, count);
            return !IsClosed;
        }

        /// <summary>Says that nothing more is read or written. A future has to be written before.</summary>
        public void Close()
        {
            if (end == 0)
                return;
            one.Touch();
            if (one.Instance.Function("stream end").Call(end) == 0)
                throw new InvalidOperationException("a future needs its value before it is closed");
            end = 0;
            IsClosed = true;
        }

        internal long Give(ComponentInstance to, int inst, Type wanted)
        {
            long k =
                to != one || end == 0 || isBusy
                    ? 0
                    : one
                        .Instance.Function("stream give")
                        .Call(inst, end, wanted.Selector, wanted.Kind == Values.Future ? 1 : 0);
            if (k == 0)
                throw new ArgumentException("not a stream or future of the type that the component wants, or not free");
            end = 0;
            return k;
        }
    }
#endif

    // An object of the game that a component has for one call.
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

        // The objects of the game that are only lent to the component for this call.
        Loan loans;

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

        public long[] LowerAll(object[] arguments)
        {
            Type t = told.Takes;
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

        public bool HasAfter
        {
            get { return told.HasAfter; }
        }

        void EndLoans()
        {
            taken = 0;
            for (; loans != null; loans = loans.Next)
                if (!loans.IsOver)
                    one.Free(loans.At);
        }
#if WASM_STACKS

        // A task: its registers stand in memory, at a place that does not depend on the component.
        public int New()
        {
            return (int)instance.Function("task new").Call(told.Words);
        }

        public void Begin(int task, object[] arguments, bool isHere)
        {
            long[] registers = LowerAll(arguments);
            int at = (int)instance.Function("task room").Call(task);
            for (int i = 0; i < registers.Length * 2; i++)
                memory.WriteInt(at + i * 4, (int)(registers[i / 2] >> (i & 1) * 32));
            instance.Function("task start").Call(task, isHere ? 1 : 0);
        }

        public object TakeAt(int at)
        {
            EndLoans();
            Type t = told.Gives;
            if (t == null)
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
            if (lent != null)
                lent.IsGone = true;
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
            ReadOnlySpan<byte> b = memory.Read(Base + at, bytes);
            long x = 0;
            for (int i = bytes - 1; i >= 0; i--)
                x = x << 8 | b[i];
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

#if WASM_STACKS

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
#if WASM_STACKS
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
                for (int i = 0; i < all.Length; i++)
                    all[i] = (char)(isUtf16 ? bytes[i * 2] | bytes[i * 2 + 1] << 8 : bytes[i]);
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
                return one.Thing(thing, t.Kind == Own);
            var r = new ComponentResource
            {
                Type = t.ValueAt,
                Thing = thing,
                IsOwned = t.Kind == Own,
            };
            if (!r.IsOwned)
                lent = r;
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
#if WASM_STACKS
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
                    thing = one.Keep(v);
                else
                {
                    loans = new Loan { Of = v, Next = loans };
                    thing = loans.At = one.Keep(loans);
                }
                if (its.IsPlain)
                    return thing;
            }
            else
            {
                ComponentResource given = v as ComponentResource ?? throw Not("a resource", v);
                if (given.Type != t.ValueAt || given.IsGone || t.Kind == Own && !given.IsOwned)
                    throw new ArgumentException("a resource of another type, or one that is gone or only borrowed");
                given.IsGone = t.Kind == Own;
                thing = given.Thing;
                if (t.Kind == Borrow && its.Home == told.Inst)
                    return thing;
            }
            return instance.Function(t.Kind == Own ? "handle give" : "handle lend").Call(told.Inst, t.ValueAt, thing);
        }
    }
}
