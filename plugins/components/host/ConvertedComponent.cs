// The game's side of a component that ComponentConverter.cs or join.mjs made a module of. It has the names of the loader for components (WASM_COMPONENTS), in a namespace of its own: a game takes one of the two. What the types are and how values lie in memory knows the module, see plugins/components/join/game.c. It needs the parts Pausing and Stacks of the core. A game that knows the functions of its components when it is built does without this file: join.mjs --known.
#if !WASM_NO_PAUSE && !WASM_NO_STACKS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Converted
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

        // Gone, or only lent for a call that is over. How many calls have it on loan.
        internal bool IsGone;
        internal int Lends;

        /// <summary>Whether it belongs to C# now. A borrowed one is only good until the function returns that got it.</summary>
        public bool IsOwned
        {
            get { return IsMine; }
        }

        internal bool IsMine;
    }

    // An object of the game that components hold as a resource. Lends: how many functions of C# have it from there. IsLoan: a component has it only for one call.
    sealed class Held
    {
        public object Of;
        public int Id,
            Lends;
        public bool IsLoan;
    }

    // What a call has on loan: a Held or a ComponentResource.
    sealed class Loan
    {
        public object Of;
        public Loan Next;
    }

    /// <summary>What a module knows by a number: a call or a stream. Nothing for a game to use.</summary>
    public abstract class ComponentThing
    {
        internal int Id;

        internal ComponentThing() { }

        // The module asks for something, and tells something: plugins/components/join/tasks.c and game.c say what.
        internal abstract long Give(int i);
        internal abstract void Hear(int what, long x);
    }

    /// <summary>
    /// The tasks of a component. Each call is one, with a stack of its own (<see cref="Stacks"/>). A function of the module resumes them and never ends.
    /// <para>C# never goes into the module by itself, because a slice can end in the middle of anything, such as the allocator of a component. It writes down what it wants, and the module asks for that between two turns.</para>
    /// <para>Make it with the imports and the store of the module, then give it the <see cref="Instance"/>.</para>
    /// </summary>
    sealed class ComponentTasks
    {
        readonly Stacks stacks;
        readonly Store store;

        // The scheduler, a function of the module that never ends, and what it waits with.
        Execution loop;
        Pending idle;
        bool isOver,
            isBroken,
            stands;

        // Whether a function of the game gave its result. Another thread may say so.
        internal volatile bool HasCome;

        // The calls that a component gave up. The game has their arguments until it answers, or knows that nobody wants the result.
        internal readonly List<HostCall> GivenUp = new List<HostCall>();

        // The function of the module that C# calls: with 1 it is the scheduler, and with 2 it only asks what C# wants.
        Function task;

        // What the module has not asked for yet.
        long[] wants = new long[8];
        int asked,
            wanted;

        // What the module knows by a number, and for a free place the number of the next one.
        object[] things = new object[8];
        int[] next = new int[8];
        int free,
            used = 1;

        Instance instance;

        /// <summary>The module that runs.</summary>
        public Instance Instance
        {
            get { return instance; }
            set
            {
                task = Its(value, "task", "i:");
                instance = value;
            }
        }

        /// <summary>Adds the functions that the tasks need. Then make the <see cref="Instance"/>.</summary>
        public ComponentTasks(Imports imports, Store store)
        {
            this.store = store;
            // This knows itself when C# may come in.
            store.AnyOrder = true;
            stacks = new Stacks(store);
            stacks.AddTo(imports);
            imports.Add("component", "ask", "iiili:l", Ask);
        }

        // The rest of what the module can ask for: ComponentInstance.
        internal HostFunction More;

        // All that the module asks of C#, see plugins/components/join/tasks.c.
        long Ask(Call c)
        {
            int a = c.Int(1),
                b = c.Int(2);
            switch (c.Int(0))
            {
                // Nobody can go on.
                case 1:
                    if (a == 3 && asked == wanted)
                        throw Trap("deadlock detected: event loop cannot make further progress");
                    idle = c.Later();
                    stands = a != 2;
                    return 0;
                // What C# wants next.
                case 2:
                    while (asked != wanted)
                    {
                        long want = wants[asked++];
                        ComponentCall one = (want & 15) == 1 ? Look((int)want >> 4) as ComponentCall : null;
                        if (one == null)
                            return want;
                        // Unless it was stopped before.
                        one.HasBegun = one.Error == null;
                        if (one.HasBegun)
                            return want;
                        Free(a = one.Id);
                    }
                    return 0;
                case 3:
                    return Find(a).Give(b);
                case 4:
                    Find(a).Hear(b, c.Long(3));
                    return 0;
                default:
                    return More == null ? throw Lie() : More(c);
            }
        }

        // Somebody may send a module that no converter made, or an older one. All that C# calls has the type of this version.
        internal static Function Its(Instance one, string name, string signature)
        {
            var f = one.Export(name) as Function;
            return f != null && f.Signature == signature ? f : throw Lie();
        }

        internal static WasmTrap Trap(string why)
        {
            return new WasmTrap(TrapKind.Trap, why);
        }

        // Of the game. A place that makes its own exception costs the app some 50 bytes more than one that calls this.
        internal static Exception Mistake(string why)
        {
            return new InvalidOperationException(why);
        }

        // For all that a module from the converter does not do.
        internal static WasmTrap Lie()
        {
            return Trap("no converter of this version made the module: convert the component again");
        }

        // ---- what the module knows by a number

        internal int Keep(object thing)
        {
            int i = free;
            if (i != 0)
                free = next[i];
            else
            {
                i = used;
                if (i == things.Length)
                {
                    // The component chooses how many there are. The lists and what is in them, as the loader counts it.
                    // The one whose length says when, last. They count when they are there.
                    Array.Resize(ref next, i * 2);
                    Array.Resize(ref things, i * 2);
                    store.Charge(i * 100L, "handles");
                }
                used++;
            }
            things[i] = thing;
            return i;
        }

        internal object Look(int i)
        {
            return (uint)i < (uint)things.Length ? things[i] : null;
        }

        internal void Free(int i)
        {
            things[i] = null;
            next[i] = free;
            free = i;
        }

        ComponentThing Find(int i)
        {
            return Look(i) as ComponentThing ?? throw Lie();
        }

        // ---- running

        /// <summary>Whether everything stands still until a function of the game gives its result, or the game does something with a stream.</summary>
        public bool IsIdle
        {
            get { return idle != null && stands && !HasCome && asked == wanted; }
        }

        // Whether C# is in the middle of a call.
        internal bool IsRunning;

        // Whether C# may go into the module now: nothing stands in its middle, or a function that it called has its turn.
        internal bool CanEnter()
        {
            return IsRunning || loop == null || idle != null;
        }

        // what: 1, the call with this number begins. 2, it begins now and runs to its end. ComponentInstance and ComponentStream have more.
        // Tells the module what C# wants, for a call or stream by its number: now when nothing stands in its middle, or C# has its turn, and else before the next turn.
        internal void Want(int what, int number, int more)
        {
            if (asked == wanted)
                asked = wanted = 0;
            if (wanted == wants.Length)
                Array.Resize(ref wants, wanted * 2);
            wants[wanted++] = (uint)(what | number << 4) | (long)more << 32;
            // A new call waits for its turn all the same.
            if (what == 1 || !CanEnter())
                return;
            bool was = IsRunning,
                isRight = false;
            IsRunning = true;
            try
            {
                task.Call(2);
                isRight = true;
            }
            finally
            {
                IsRunning = was;
                isBroken |= !isRight;
            }
            // Somebody may be able to go on.
            stands = false;
        }

        internal void MustLive()
        {
            if (IsRunning ? isBroken : isOver | isBroken)
                throw Trap("cannot enter component instance: an error stopped the components of this store");
        }

        // It gets its turn after those that began before.
        internal void Begin(ComponentCall one, object there, string name, int how)
        {
            MustLive();
            var words = there as Global;
            if (words == null)
                throw new WasmTrap(TrapKind.Unlinkable, "the component exports no function " + name);
            one.Id = Keep(one);
            Want(how, one.Id, (int)words.Value);
        }

        internal void MustNotRun()
        {
            // Before anything is touched, for this is a mistake of the game and no end of the component.
            if (IsRunning || store.IsBusy)
                throw Mistake("the component is running");
        }

        /// <summary>Goes on for about so many steps with all calls, also with what one left behind that is done already.</summary>
        public void Run(long steps)
        {
            MustNotRun();
            MustLive();
            isOver = IsRunning = true;
            // First this, for another thread can answer meanwhile.
            bool hasCome = HasCome;
            HasCome = false;
            if (hasCome)
                for (int i = GivenUp.Count - 1; i >= 0; i--)
                {
                    HostCall one = GivenUp[i];
                    if (!one.IsThrough)
                        continue;
                    one.GiveBack();
                    GivenUp[i] = GivenUp[GivenUp.Count - 1];
                    GivenUp.RemoveAt(GivenUp.Count - 1);
                }
            try
            {
                Pending was = idle;
                idle = null;
                was?.Done(0);
                if ((loop = loop ?? task.Begin(1)).Run(steps))
                    throw Lie();
                isOver = false;
            }
            finally
            {
                IsRunning = false;
                // After an error nothing runs again, and the store gets the memory of all calls back.
                if (isOver)
                    Stop();
            }
        }

        // The steps that all calls took until now.
        internal long Steps()
        {
            return loop == null ? 0 : loop.Steps;
        }

        // Nothing runs again.
        internal void Stop()
        {
            MustNotRun();
            isOver = true;
            idle = null;
            loop?.Stop();
            stacks.Stop();
        }
    }

    /// <summary>What a function of C# sees of a call that a component makes.</summary>
    public sealed class HostCall : ComponentThing
    {
        /// <summary>The arguments: bool, byte to ulong, float, double, a char as int, string, byte[] and other arrays of numbers, object[] for any other list, for a record and a tuple, <see cref="Case"/>, null or the value for an option, uint for flags, <see cref="ComponentResource"/> or your own object for a resource.</summary>
        public object[] Arguments
        {
            get { return Got; }
        }

        internal object[] Got;
        internal ComponentInstance One;

        // Of the core. The function that is called, for the types of streams.
        internal Call Core;
        internal int Words;
        internal Loan Lent;
        internal object Result;

        // The bytes that count for it since it said that its result comes later.
        internal long Held;

        // Goes on with the module when the result comes later. Whoever takes it does that: this may be two threads.
        Pending pending;
        volatile bool isDone;

        /// <summary>Whether the component does not want the result any more. Until the game asks this, or gives a result all the same, the arguments count for <see cref="Limits.Bytes"/>: nobody else knows how long the game keeps them.</summary>
        public bool IsCancelled
        {
            get
            {
                if (isCancelled)
                    One.Tasks.HasCome = isHeard = true;
                return isCancelled;
            }
        }

        bool isCancelled;
        volatile bool isHeard;

        // Whether the game answered a call that was given up, or knows of it.
        internal bool IsThrough
        {
            get { return isDone || isHeard; }
        }

        // What counted for the arguments.
        internal void GiveBack()
        {
            One.Store.Charge(-Held, null);
            Held = 0;
        }

        public object this[int i]
        {
            get
            {
                // A component of a stranger says itself what it gives.
                if ((uint)i >= (uint)Got.Length)
                    throw ComponentTasks.Lie();
                return Got[i];
            }
        }

        /// <summary>Takes fuel for work whose size the component chose.</summary>
        public void Spend(long steps)
        {
            if (steps < 0)
                throw ComponentTasks.Trap("a length below zero");
            One.Store.Spend(steps);
        }

        /// <summary>The two ends of a new stream or future for the result of this function: the component gets what this gives, and the game writes into <paramref name="writer"/>.</summary>
        /// <param name="at">Where its type stands when the result is a tuple, or -1 when it is the result itself.</param>
        public ComponentStream Stream(int at, out ComponentStream writer)
        {
            return One.Pair(Words, 1, at, out writer);
        }

        /// <summary>Says that the result comes later: what the function returns does not count then. Give it with <see cref="Done"/>. Only for calls that began with <see cref="ComponentInstance.Begin"/>.</summary>
        public HostCall Later()
        {
            if (Held == 0)
            {
                // The game has the arguments until it gives the result, and the component chose how many calls wait at a time.
                One.Store.Charge(Held = One.Taken + 1000, "arguments of calls that wait");
                pending = Core.Later();
            }
            return this;
        }

        /// <summary>Gives the result. May come from another thread.</summary>
        public void Done(object result = null)
        {
            if (isDone)
                throw ComponentTasks.Mistake("the result is there already");
            Result = result;
            isDone = true;
            GoOn();
            One.Tasks.HasCome = true;
        }

        void GoOn()
        {
            Interlocked.Exchange(ref pending, null)?.Done(0);
        }

        // The function is over, and with it what was only lent to it.
        internal void End()
        {
            for (; Lent != null; Lent = Lent.Next)
                if (Lent.Of is Held it)
                    it.Lends--;
                else
                    ((ComponentResource)Lent.Of).IsGone = true;
        }

        internal override long Give(int i)
        {
            long n = One.Say(Result);
            return n < 0 ? throw One.Wrong() : n;
        }

        internal override void Hear(int what, long x)
        {
            // An answer of a wrong type.
            if (what == 1)
                throw One.Wrong();
            End();
            One.Tasks.Free(Id);
            // The component gave it up. The answer may be there already, and it does not know that yet.
            isCancelled = what != 0 && !isDone;
            if (isCancelled && Held > 0)
            {
                One.Tasks.GivenUp.Add(this);
                // What is left of such a call: this and the arguments.
                Held -= 800;
                One.Store.Charge(-800, null);
            }
            else
                GiveBack();
            if (what != 0)
                GoOn();
        }
    }

    /// <summary>What a component may use: functions and resources of C#.</summary>
    public sealed class ComponentImports
    {
        internal readonly Dictionary<string, object> Items = new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>With this a function that nobody gives is no error until the component calls it.</summary>
        public bool MissingFunctionsTrap;

        // Versions that work together have one name: 0.2.1 and 0.2.6 are both 0.2, 1.2.3 and 1.4.0 are both 1.
        internal static string Key(string name)
        {
            int at = name.IndexOf('@'),
                end = name.IndexOf('#');
            if (at < 0 || at > end || name.IndexOf('-', at, end - at) >= 0)
                return name;
            for (int from = at + 1; ; )
            {
                int dot = name.IndexOf('.', from);
                if (dot < 0 || dot > end)
                    return name;
                if (dot - from != 1 || name[from] != '0')
                    return name.Substring(0, dot) + name.Substring(end);
                from = dot + 1;
            }
        }

        /// <summary>Gives a function that a component imports by itself, outside of an interface.</summary>
        public ComponentImports Add(string name, Func<HostCall, object> function)
        {
            return Add("", name, function);
        }

        /// <summary>Gives a function of an interface, such as Add("game:host/log@1.0.0", "say", c => { Say((string)c[0]); return null; }). Versions that work together are the same.</summary>
        public ComponentImports Add(string @interface, string name, Func<HostCall, object> function)
        {
            Items[Key(@interface + "#" + name)] = function ?? throw new ArgumentNullException(nameof(function));
            return this;
        }

        /// <summary>Says what happens when a component lets go of a resource that C# made: the object that a function gave for it.</summary>
        public ComponentImports AddResource(string @interface, string name, Action<object> dropped = null)
        {
            Items[Key(@interface + "#[resource-drop]" + name)] = dropped;
            return this;
        }
    }

    /// <summary>The module that was made of a component, read and checked.</summary>
    public sealed class ComponentModule
    {
        /// <summary>The module itself.</summary>
        public readonly Module Module;

        public ComponentModule(byte[] file)
            : this(new Module(file)) { }

        /// <summary>One that is there already, such as from <see cref="Loader"/> with a signature.</summary>
        public ComponentModule(Module module)
        {
            Module = module;
            if (Array.IndexOf(module.ExportNames, "task type") < 0)
                throw new WasmTrap(
                    TrapKind.Malformed,
                    "nobody made this module of a component, or for a game that knows its types"
                );
        }
    }

    // The hash code of names that a module chose, as NameHash of the core, which a plugin cannot use. That of .NET has a secret for each process, but that of Unity's class library is the same everywhere: a module brought 16,000 exports of one code, and the table of them took 2.4 s.
    sealed class Names : IEqualityComparer<string>
    {
        readonly ulong secret = ((ulong)Guid.NewGuid().GetHashCode() << 32 | (uint)Guid.NewGuid().GetHashCode()) | 1;

        public bool Equals(string x, string y)
        {
            return string.Equals(x, y);
        }

        public int GetHashCode(string s)
        {
            ulong h = secret;
            foreach (char c in s)
            {
                h = (h ^ c) * secret;
                h ^= h >> 29;
            }
            return (int)(h >> 32);
        }
    }

    /// <summary>A component that runs. Its functions have names such as "add", or "game:plugin/shop@1.0.0#buy" when an interface has them.</summary>
    public sealed class ComponentInstance
    {
        // A constant costs the app as much as a line of code, so numbers stand where they are used, with a word beside them.

        /// <summary>The instance of the module.</summary>
        public readonly Instance Instance;
        internal readonly ComponentTasks Tasks;
        internal readonly Store Store;
        readonly Function type;
        readonly bool isPlain;

        // What the game says to the module: the bytes, and each value by its number, for what is wrong or an object of the game.
        byte[] said = new byte[64];
        int length,
            count;
        object[] values;

        // What the module says to the game.
        byte[] heard;
        int at,
            deep;

        // The bytes that C# took for that, and what was only lent with it.
        internal long Taken;
        Loan lent;

        // The call whose arguments go into the module.
        ComponentCall begins;

        // What was wrong with the last value.
        WasmTrap wrong;

        internal WasmTrap Wrong()
        {
            return wrong ?? ComponentTasks.Lie();
        }

        // What the module calls: a function, what hears of the end of an object, or the name of what is not there.
        readonly List<object> asked = new List<object>();

        // The names of what it gives, by the names that versions have in common.
        readonly Dictionary<string, object> functions = new Dictionary<string, object>(new Names());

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
            Store = store = store ?? new Store();
            imports = imports ?? new ComponentImports();
            Tasks = new ComponentTasks(raw, store);
            Tasks.More = More;
            foreach (string name in component.Module.ExportNames)
            {
                char sign = name.Length == 0 ? ' ' : name[0];
                // What the component wants of the game, or tells it: the end of an object. The module calls both by their number.
                if (sign != '<' && sign != '>')
                {
                    functions[ComponentImports.Key(name)] = name;
                    continue;
                }
                string its = name.Substring(1);
                imports.Items.TryGetValue(ComponentImports.Key(its), out object found);
                if (found == null && !imports.MissingFunctionsTrap && sign == '<')
                    throw new WasmTrap(
                        TrapKind.Unlinkable,
                        "unknown import: " + its + ". ComponentImports.Add has to give it"
                    );
                asked.Add(found ?? its);
            }
            // Its start functions may call C# already.
            Tasks.Instance = Instance = new Instance(component.Module, raw, store);
            type = ComponentTasks.Its(Instance, "task type", "iii:i");
            isPlain = type.Call(0, 0, 0) != 0;
        }

        // ---- calls

        // The place of its words in the module, or null.
        object Find(string name)
        {
            return functions.TryGetValue(ComponentImports.Key(name), out object its)
                ? Instance.Export((string)its) as Global
                : null;
        }

        /// <summary>Whether it gives a function of this name.</summary>
        public bool Has(string name)
        {
            return Find(name) != null;
        }

        ComponentCall Begin(string name, object[] arguments, int how)
        {
            var one = new ComponentCall(this, arguments);
            Tasks.Begin(one, Find(name), name, how);
            return one;
        }

        /// <summary>A call that can take many frames. Nothing runs before <see cref="ComponentCall.Run"/>, which also says when an argument is wrong; do not change arrays among the arguments before it is done. Several may be open at a time. In a component without async functions the one that began last goes on first.</summary>
        public ComponentCall Begin(string name, params object[] arguments)
        {
            return Begin(name, arguments, 1);
        }

        /// <summary>Calls a function. For the types of values see <see cref="HostCall.Arguments"/>.</summary>
        /// <returns>The result, or null when there is none.</returns>
        public object Call(string name, params object[] arguments)
        {
            // In the middle of another call it runs now and to its end. So it can when no function of the component is async, and that is faster than a turn of the scheduler.
            if (Tasks.IsRunning || isPlain && Tasks.CanEnter())
            {
                ComponentCall here = Begin(name, arguments, 2);
                return here.Error == null ? here.Result : throw here.Error;
            }
            ComponentCall one = Begin(name, arguments);
            // It comes back early when an older call is done.
            long all = Store.MaxSteps,
                before = Tasks.Steps(),
                left = all;
            while (!one.Run(left))
            {
                if (one.IsWaiting)
                    throw ComponentTasks.Mistake("the component waits for a function of C#: call it with Begin");
                // Coming back costs C# something too, and a module can do it at each step.
                all -= 100;
                if ((left = all - (Tasks.Steps() - before)) <= 0)
                {
                    Tasks.Stop();
                    throw new WasmTrap(TrapKind.Limit, "out of fuel: more steps than Limits.Fuel. An endless loop?");
                }
            }
            return one.Result;
        }

        /// <summary>Goes on for about so many steps with what calls left behind that are done already, such as a task that still writes. Says whether nothing is left that could go on now. A call does this too while it runs.</summary>
        public bool Run(long steps)
        {
            Tasks.Run(steps);
            return Tasks.IsIdle;
        }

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
            Services.End(Store);
            return code;
        }

        /// <summary>The function of a program, for <see cref="Begin(string, object[])"/>.</summary>
        public string RunName
        {
            get { return Has("wasi:cli/run@0.3.0#run") ? "wasi:cli/run@0.3.0#run" : "wasi:cli/run@0.2.0#run"; }
        }

        readonly object[] none = new object[0];

        // How many turns from a component to C# this thread is in, whatever component and store: all of them share its stack.
        [ThreadStatic]
        static int turns;

        // One turn: how many of them fit on a stack decides this method, so all that comes before and after stands in others.
        long FromComponent(Call c)
        {
            HostCall call = Heard(c, out Func<HostCall, object> f);
            // A turn from C# into the component and back takes 1 to 3 KB of the thread's stack, more than Limits.Nesting counts for it.
            if (turns == 62)
                throw new WasmTrap(TrapKind.Limit, "C# and components call each other too deep");
            turns++;
            object gave = null;
            bool isRight = false;
            try
            {
                gave = f(call);
                isRight = true;
            }
            // (string)c[0], where the component says that it gives a number.
            catch (InvalidCastException e)
            {
                throw new WasmTrap(
                    TrapKind.Trap,
                    "a C# function wants other values than the component gives: " + e.Message,
                    e
                );
            }
            finally
            {
                turns--;
                if (!isRight)
                {
                    call.End();
                    call.GiveBack();
                }
            }
            // The function may have called the component and taken its error for itself.
            Tasks.MustLive();
            if (call.Held == 0)
            {
                call.Result = gave;
                // A module that lies never says that the call is over, and nobody counted them.
                call.Got = none;
            }
            return 0;
        }

        object Asked(int i)
        {
            return (uint)i < (uint)asked.Count ? asked[i] : null;
        }

        HostCall Heard(Call c, out Func<HostCall, object> f)
        {
            f =
                Asked(c.Int(2)) as Func<HostCall, object>
                ?? throw ComponentTasks.Trap("nothing gives the function " + Asked(c.Int(2)));
            var call = Tasks.Look(c.Int(1)) as HostCall ?? throw ComponentTasks.Lie();
            call.Core = c;
            call.Words = c.Int(4);
            call.Got = Hear(c.Memory, c.Long(3)) as object[] ?? none;
            call.Lent = lent;
            return call;
        }

        // ---- resources and streams

        /// <summary>Lets go of a resource that a component gave to C#.</summary>
        public void Drop(ComponentResource resource)
        {
            if (resource.Of != this)
                throw ComponentTasks.Mistake("a resource of another component");
            if (resource.IsGone || !resource.IsMine)
                throw ComponentTasks.Mistake("the resource is gone, or was only borrowed");
            if (resource.Lends > 0)
                throw ComponentTasks.Mistake("the resource is lent to a call that runs");
            Tasks.MustLive();
            resource.IsGone = true;
            Tasks.Want(8, resource.Type, resource.Thing);
        }

        /// <summary>The two ends of a new stream or future for a parameter of a function: call it with what this gives, and write into <paramref name="writer"/>.</summary>
        /// <param name="parameter">Which one, from 0 on.</param>
        public ComponentStream Stream(string name, int parameter, out ComponentStream writer)
        {
            return Pair(Find(name) is Global words ? (int)words.Value : 0, 0, parameter, out writer);
        }

        internal ComponentStream Pair(int words, int isResult, int i, out ComponentStream writer)
        {
            Tasks.MustLive();
            int its = words == 0 ? 0 : (int)type.Call(words, isResult, i);
            if (its == 0)
                throw ComponentTasks.Trap("the type there is no stream and no future");
            var reader = new ComponentStream(this, true, its < 0);
            writer = new ComponentStream(this, false, its < 0);
            Tasks.Want(3, reader.Id, its);
            Tasks.Want(4, writer.Id, 0);
            return reader;
        }

        // An object of the game that the component names. isForGood: it gives it back, or lets go of it.
        object Take(int number, bool isForGood)
        {
            // The module knows of which resource it is. One that lies can call any function of the game with any object anyway.
            var one = Tasks.Look(number) as Held;
            if (one == null)
                throw ComponentTasks.Lie();
            if (!isForGood)
            {
                one.Lends++;
                lent = new Loan { Of = one, Next = lent };
                return one.Of;
            }
            if (one.IsLoan)
                throw ComponentTasks.Trap("the component gives away what was only lent to it");
            if (one.Lends > 0)
                throw ComponentTasks.Trap("the resource is lent to a function of the game that is not over");
            Tasks.Free(number);
            return one.Of;
        }

        // Of a call that is over.
        internal void EndLoans(Loan one)
        {
            for (; one != null; one = one.Next)
                if (one.Of is ComponentResource its)
                    its.Lends--;
                else
                {
                    var it = (Held)one.Of;
                    if (it.Lends > 0)
                        throw ComponentTasks.Trap(
                            "a function of the game still has what was lent for a call that is over"
                        );
                    Tasks.Free(it.Id);
                }
        }

        // What the module asks for beside what ComponentTasks has, see game.c: the bytes that the game said last (5), something about one of their values (6), a function of the game (7), and the end of one of its objects (8).
        long More(Call c)
        {
            if (c.Int(0) == 5)
            {
                c.Memory.Write(c.Int(1), new ReadOnlySpan<byte>(said, 0, length));
                return 0;
            }
            if (c.Int(0) == 7)
                return FromComponent(c);
            if (c.Int(0) == 8)
            {
                object thing = Take(c.Int(1), true);
                (Asked(c.Int(2) - 1) as Action<object>)?.Invoke(thing);
                return 0;
            }
            int how = c.Int(2) & 15,
                its = (int)c.Long(3);
            // A new call of the game, or a stream that a component gives to it.
            if (how == 6)
            {
                var call = new HostCall { One = this };
                return call.Id = Tasks.Keep(call);
            }
            if (how == 7)
                return new ComponentStream(this, true, its != 0).Id;
            // A module that lies asks in a call that it makes itself, where nothing of the game goes into it.
            if ((how == 1 || how == 3) && begins == null)
                throw ComponentTasks.Lie();
            object v = (uint)c.Int(1) < (uint)count ? values[c.Int(1)] : null;
            string why = null;
            if (how == 5)
                why =
                    "the component wants "
                    + Encoding.UTF8.GetString(c.Memory.Read(its, (int)((uint)c.Int(2) >> 4)))
                    + " and got "
                    + (v == null ? "null" : v.GetType().Name);
            else if (how == 4)
            {
                if (v is ComponentStream s && s.One == this && s.IsFree())
                    return s.Id;
                why = "not a stream or future of this component, or not free";
            }
            // Bit 0: only lent. Bit 1: an object of the game.
            else if (how > 1)
            {
                if (v != null)
                {
                    var one = new Held { Of = v, IsLoan = how == 3 };
                    if (how == 3)
                        begins.Lent = new Loan { Of = one, Next = begins.Lent };
                    return one.Id = Tasks.Keep(one);
                }
                why = "the component wants an object and got null";
            }
            else
            {
                var given = v as ComponentResource;
                // Its number means something else in another component.
                if (given == null || given.Of != this)
                    why = "not a resource of this component";
                else if (given.Type != its || given.IsGone || how == 0 && !given.IsMine)
                    why = "a resource of another type, or one that is gone or only borrowed";
                else if (how == 0 && given.Lends > 0)
                    why = "the resource is lent to a call that runs";
                else
                {
                    given.IsGone = how == 0;
                    if (how == 1)
                    {
                        given.Lends++;
                        begins.Lent = new Loan { Of = given, Next = begins.Lent };
                    }
                    return (uint)given.Thing;
                }
            }
            wrong = ComponentTasks.Trap(why);
            return -1;
        }

        // ---- values, as plugins/components/join/game.c has them

        // How many bytes the module has to take, or -1.
        internal long Say(object v, ComponentCall call = null)
        {
            length = count = 0;
            values = new object[16];
            begins = call;
            try
            {
                Put(v);
                return length;
            }
            catch (Exception e)
            {
                // Something that no component can have, such as a date.
                wrong = ComponentTasks.Trap(e.Message);
                return -1;
            }
        }

        // Room for so many bytes more.
        void Room(int more)
        {
            length += more;
            if (length > said.Length)
            {
                var longer = new byte[length * 2];
                Buffer.BlockCopy(said, 0, longer, 0, said.Length);
                said = longer;
            }
        }

        void Put(byte[] bytes)
        {
            Room(bytes.Length);
            Buffer.BlockCopy(bytes, 0, said, length - bytes.Length, bytes.Length);
        }

        void Put(int what, long x)
        {
            Room(9);
            said[length - 9] = (byte)what;
            for (int i = 8; i > 0; i--, x >>= 8)
                said[length - i] = (byte)x;
        }

        void Put(object v)
        {
            if (count == values.Length)
                Array.Resize(ref values, count * 2);
            values[count++] = v;
            if (v is string s)
            {
                byte[] text = Encoding.UTF8.GetBytes(s);
                Put(12, text.Length);
                Put(text);
            }
            else if (v is Array all)
            {
                // The type of its numbers is that of the first one.
                int kind = v is object[] || all.Length == 0 ? 0 : (int)System.Convert.GetTypeCode(all.GetValue(0)) - 4;
                if (kind > 0 && kind < 11)
                {
                    var bytes = v as byte[];
                    if (bytes == null)
                        Buffer.BlockCopy(all, 0, bytes = new byte[Buffer.ByteLength(all)], 0, bytes.Length);
                    Put(64 + kind, all.Length);
                    Put(bytes);
                    return;
                }
                Put(14, all.Length);
                for (int i = 0; i < all.Length; i++)
                    Put(all.GetValue(i));
            }
            else if (v is Case one)
            {
                Put(20, one.Index);
                Put(one.Index < 0 ? one.Name : null);
                Put(one.Value);
            }
            else if (v is bool yes)
                Put(0, yes ? 1 : 0);
            else if (v is float f)
                Put(9, Bits.Of(f));
            else if (v is double d)
                Put(10, Bits.Of(d));
            else if (v is ulong x)
                Put(7, (long)x);
            else if (v is IConvertible n)
                Put(7, n.ToInt64(null));
            else
                Put(v == null ? 13 : 30, 0);
        }

        void Hold(long bytes)
        {
            Taken += bytes;
            if (Taken > 64 << 20)
                throw new WasmTrap(TrapKind.Limit, "too much memory: values of a component");
            // Outside of a call the game chose how often, and there is no fuel.
            if (Store.IsBusy)
                Store.Spend(bytes >> 4);
        }

        // place: where it stands, and in the upper half how many bytes. 0: there is none.
        internal object Hear(Memory memory, long place)
        {
            Taken = at = deep = 0;
            lent = null;
            if (place == 0)
                return null;
            var size = (long)((ulong)place >> 32);
            Hold(size);
            heard = memory.Read((int)place, (int)size).ToArray();
            // Somebody may send a module that no converter made.
            try
            {
                return Get();
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                throw ComponentTasks.Lie();
            }
        }

        object Get()
        {
            int what = heard[at];
            long x = BitConverter.ToInt64(heard, at + 1);
            at += 9;
            switch (what)
            {
                case 0:
                    return x != 0;
                case 1:
                    return (sbyte)x;
                case 2:
                    return (byte)x;
                case 3:
                    return (short)x;
                case 4:
                    return (ushort)x;
                case 5:
                // A letter.
                case 11:
                    return (int)x;
                case 6:
                    return (uint)x;
                case 7:
                    return x;
                case 8:
                    return (ulong)x;
                case 9:
                    return Bits.Float(x);
                case 10:
                    return Bits.Double(x);
                case 13:
                    return null;
                // A resource of the component, for good or on loan.
                case 24:
                case 25:
                {
                    var its = new ComponentResource
                    {
                        Of = this,
                        Type = (int)(x >> 32),
                        Thing = (int)x,
                        IsMine = what == 24,
                    };
                    if (what == 25)
                        lent = new Loan { Of = its, Next = lent };
                    return its;
                }
                // An object of the game, for good or on loan.
                case 28:
                case 29:
                    return Take((int)x, what == 28);
                case 26:
                    return Tasks.Look((int)x) as ComponentStream ?? throw ComponentTasks.Lie();
            }
            // Each of what follows takes a byte at least, and no type is deeper than 100.
            if ((ulong)x > (ulong)(heard.Length - at) || ++deep > 110)
                throw ComponentTasks.Lie();
            object r;
            // A text, one of several cases, a list, or numbers as they stand in memory.
            if (what == 12)
                r = Encoding.UTF8.GetString(heard, (at += (int)x) - (int)x, (int)x);
            else if (what == 20)
            {
                var name = Get() as string;
                r = new Case((int)x, Get(), name);
            }
            else if (what == 14)
            {
                Hold(x * 40);
                var all = new object[x];
                for (int i = 0; i < all.Length; i++)
                    all[i] = Get();
                r = all;
            }
            else
            {
                // The first two as new sbyte[] and new ushort[] would each bring a KB of .NET's code with them, which no other code in the app needs.
                Array all =
                    what == 65 ? Array.CreateInstance(typeof(sbyte), (int)x)
                    : what == 68 ? Array.CreateInstance(typeof(ushort), (int)x)
                    : what == 66 ? new byte[x]
                    : what == 67 ? new short[x]
                    : what == 69 ? new int[x]
                    : what == 70 ? new uint[x]
                    : what == 71 ? new long[x]
                    : what == 72 ? new ulong[x]
                    : what == 73 ? (Array)new float[x]
                    : new double[x];
                int bytes = Buffer.ByteLength(all);
                Buffer.BlockCopy(heard, at, all, 0, bytes);
                at += bytes;
                r = all;
            }
            deep--;
            return r;
        }
    }

    /// <summary>A call into a component that can stop in the middle and go on later, such as in the next frame. See <see cref="ComponentInstance.Begin(string, object[])"/>.</summary>
    public sealed class ComponentCall : ComponentThing
    {
        readonly ComponentInstance one;
        readonly object[] arguments;

        // What the component has of the game until it is over.
        internal Loan Lent;
        internal bool HasBegun;
        bool isDone;
        object result;

        // What was wrong with its arguments, or that it was stopped.
        internal Exception Error;

        /// <summary>Whether it came to its end.</summary>
        public bool IsDone
        {
            get { return isDone; }
        }

        /// <summary>What the function gave, when it is done.</summary>
        public object Result
        {
            get { return result; }
        }

        /// <summary>Whether it cannot go on before a function of the game gives its result, or the game writes or reads a stream that it has. Then ask again in the next frame.</summary>
        public bool IsWaiting
        {
            get { return one.Tasks.IsIdle; }
        }

        internal ComponentCall(ComponentInstance one, object[] arguments)
        {
            this.one = one;
            this.arguments = arguments;
        }

        internal override long Give(int i)
        {
            long n = one.Say(arguments, this);
            // That ends nothing but this call, which did not begin yet.
            if (n < 0)
                Hear(1, 0);
            return n;
        }

        internal override void Hear(int what, long x)
        {
            one.EndLoans(Lent);
            if (what == 1)
                Error = one.Wrong();
            else
                result = one.Hear(one.Instance.Memory, x);
            isDone = what == 0;
            one.Tasks.Free(Id);
        }

        /// <summary>Goes on for about so many steps, and says whether it is done.</summary>
        public bool Run(long steps)
        {
            if (!IsDone && Error == null)
                one.Tasks.Run(steps);
            if (Error != null)
                throw Error;
            return IsDone;
        }

        /// <summary>Gives it up. When it did not begin yet, that is all. Else the component ends as after an error, with all its calls, and the store gets their memory back: nobody knows in the middle of what they stand.</summary>
        public void Stop()
        {
            if (IsDone || Error != null)
                return;
            if (HasBegun)
                one.Tasks.Stop();
            Error = new InvalidOperationException("the call was stopped");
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

    /// <summary>
    /// C#'s end of a stream or a future of a component: one reads, or one writes. Nothing here waits. Ask again in the next frame, after the component had time to run.
    /// </summary>
    public sealed class ComponentStream : ComponentThing
    {
        internal readonly ComponentInstance One;
        readonly bool reads,
            isFuture;

        // isAsked: the module has room for so many values. isOver: closed by the game, or given away.
        bool isAsked,
            isClosed,
            isOver;
        int most;
        Array got,
            unsent;
        Exception wrong;

        internal ComponentStream(ComponentInstance one, bool reads, bool isFuture)
        {
            One = one;
            this.reads = reads;
            this.isFuture = isFuture;
            Id = one.Tasks.Keep(this);
        }

        /// <summary>Whether the other end is gone, or a future has its value. Nothing more comes or can be written.</summary>
        public bool IsClosed
        {
            get { return isClosed && got == null; }
        }

        /// <summary>Whether what was written last has not been taken yet.</summary>
        public bool IsBusy
        {
            get
            {
                // A list of another type. The game hears of it now, or when it wrote.
                Exception e = wrong;
                wrong = null;
                return e == null ? unsent != null : throw e;
            }
        }

        // Whether a component may have it.
        internal bool IsFree()
        {
            return reads && !isOver && !isAsked && got == null;
        }

        void Need(bool toRead)
        {
            if (isOver)
                throw ComponentTasks.Mistake("the stream was closed or given away");
            if (reads != toRead)
                throw ComponentTasks.Mistake(toRead ? "this end writes" : "this end reads");
            One.Tasks.MustLive();
        }

        /// <summary>What has come: a list of at most so many values, as byte[] for bytes, or of a future a list with its one value. Null when nothing is there yet.</summary>
        public Array Read(int most)
        {
            Need(true);
            if (got == null && !isClosed && !isAsked)
            {
                isAsked = true;
                this.most = isFuture ? 1 : Math.Max(1, most);
                One.Tasks.Want(5, Id, this.most);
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
                throw ComponentTasks.Mistake("the component has not taken the last values yet");
            if (isClosed)
                return false;
            if (isFuture && list.Length != 1)
                throw ComponentTasks.Trap("a future has one value");
            unsent = list;
            One.Tasks.Want(6, Id, 0);
            return IsBusy || !isClosed;
        }

        /// <summary>Says that nothing more is read or written. A future has to be written before, and ends when its value is taken.</summary>
        public void Close()
        {
            if (isOver)
                return;
            if (isFuture && !reads && !isClosed && unsent == null)
                throw ComponentTasks.Mistake("a future needs its value before it is closed");
            One.Tasks.MustLive();
            isOver = isClosed = true;
            got = null;
            One.Tasks.Want(7, Id, 0);
        }

        internal override long Give(int i)
        {
            long n = One.Say(unsent);
            if (n < 0)
                Hear(2, 0);
            return n;
        }

        // Bit 0: the other end is gone. Bit 1: the values were wrong. Bit 2: this end is no longer the game's.
        internal override void Hear(int what, long x)
        {
            if ((what & 4) != 0)
            {
                isOver = true;
                One.Tasks.Free(Id);
                return;
            }
            isClosed |= (what & 1) != 0;
            if ((what & 2) != 0)
                wrong = One.Wrong();
            unsent = null;
            if (!reads)
                return;
            isAsked = false;
            // The other end can be gone before the game took what came last.
            if (x == 0)
                return;
            // Only a module that lies has something to tell in its start function.
            if (One.Instance == null)
                throw ComponentTasks.Lie();
            got = One.Hear(One.Instance.Memory, x) as Array;
            if (got == null || got.Length > most)
                throw ComponentTasks.Lie();
        }
    }
}
#endif
