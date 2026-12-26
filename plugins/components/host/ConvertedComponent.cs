// The game's side of a component that ComponentConverter.cs or join.mjs made a module of. It has the names of the loader for components (WASM_COMPONENTS), in a namespace of its own: a game takes one of the two. What the types are and how values lie in memory knows the module, see plugins/components/join/game.c. This file needs ComponentTasks.cs beside it, and the parts Pausing and Stacks of the core.
#if !WASM_NO_PAUSE && !WASM_NO_STACKS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;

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

        // Gone, or only lent for a call that is over. How many calls have it on loan.
        internal bool IsGone;
        internal int Lends;

        /// <summary>Whether it belongs to C# now. A borrowed one is only good until the function returns that got it.</summary>
        public bool IsOwned { get; internal set; }
    }

    // An object of the game that components hold as a resource. Lends: how many functions of C# have it from there. IsLoan: a component has it only for one call.
    sealed class Held
    {
        public object Of;
        public int Type,
            Id,
            Lends;
        public bool IsLoan;
    }

    // What a call has on loan: a Held or a ComponentResource.
    sealed class Loan
    {
        public object Of;
        public Loan Next;
    }

    /// <summary>What a function of C# sees of a call that a component makes.</summary>
    public sealed class HostCall : ComponentThing
    {
        /// <summary>The arguments: bool, byte to ulong, float, double, a char as int, string, byte[] and other arrays of numbers, object[] for any other list, for a record and a tuple, <see cref="Case"/>, null or the value for an option, uint for flags, <see cref="ComponentResource"/> or your own object for a resource.</summary>
        public object[] Arguments { get; internal set; }
        internal ComponentInstance One;

        // Of the core. The function that is called, for the types of streams.
        internal Call Core;
        internal int Words;
        internal Loan Lent;
        internal object Result;

        // Goes on with the module when the result comes later. Whoever takes it does that: this may be two threads.
        Pending pending;
        long held;
        volatile bool isDone;

        /// <summary>Whether the component does not want the result any more.</summary>
        public bool IsCancelled { get; private set; }

        public object this[int i]
        {
            get
            {
                // A component of a stranger says itself what it gives.
                if ((uint)i >= (uint)Arguments.Length)
                    throw ComponentTasks.Trap("the component gives a C# function fewer arguments than it needs");
                return Arguments[i];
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
            if (held == 0)
            {
                // The game has the arguments until it gives the result, and the component chose how many calls wait at a time.
                One.Store.Take(held = One.Taken + 1000, "arguments of calls that wait");
                pending = Core.Wait();
            }
            return this;
        }

        /// <summary>Gives the result. May come from another thread.</summary>
        public void Done(object result = null)
        {
            if (isDone)
                throw new InvalidOperationException("the result is there already");
            Result = result;
            isDone = true;
            GoOn();
            One.Tasks.HasCome = true;
        }

        void GoOn()
        {
            Interlocked.Exchange(ref pending, null)?.Done();
        }

        internal bool IsLater
        {
            get { return held > 0; }
        }

        // The function is over, and with it what was only lent to it.
        internal void End()
        {
            One.Store.Take(-held, null);
            held = 0;
            for (; Lent != null; Lent = Lent.Next)
                if (Lent.Of is Held it)
                    it.Lends--;
                else
                    ((ComponentResource)Lent.Of).IsGone = true;
        }

        internal override long Give(int i)
        {
            return One.Say(Result);
        }

        internal override void Hear(int what, long x)
        {
            // An answer of a wrong type.
            if (what == 1)
                throw One.Wrong;
            End();
            One.Tasks.Free(Id);
            if (what == 0)
                return;
            // The component gave it up. The answer may be there already, and it does not know that yet.
            IsCancelled = !isDone;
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

    /// <summary>The module that was made of a component, read and checked.</summary>
    public sealed class ComponentModule
    {
        /// <summary>The module itself.</summary>
        public readonly Module Module;

        public ComponentModule(byte[] file)
            : this(new Module(file)) { }

        internal ComponentModule(Module module)
        {
            Module = module;
            if (Array.IndexOf(module.ExportNames, "task type") < 0)
                throw new WasmTrap(
                    TrapKind.Malformed,
                    "nobody made this module of a component, or for a game that knows its types"
                );
        }
    }

    /// <summary>A component that runs. Its functions have names such as "add", or "game:plugin/shop@1.0.0#buy" when an interface has them.</summary>
    public sealed class ComponentInstance
    {
        // What a value is: plugins/components/join/game.c has all of them. Numbers from 1 to 10 are S8 to F64, in the order of TypeCode.
        const int Bool = 0,
            S64 = 7,
            F32 = 9,
            F64 = 10,
            Char = 11,
            Text = 12,
            Nothing = 13,
            List = 14,
            Variant = 20,
            Own = 24,
            Borrow = 25,
            Stream_ = 26,
            OfGame = 4,
            Other = 30,
            Numbers = 64;

        // What the values of one call may take, for the module says how long they are.
        const long Most = 64 << 20;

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
        Exception wrong;
        internal Exception Wrong
        {
            get { return wrong ?? new ArgumentException("a value of another type"); }
        }

        // What it gives, by the names that versions have in common.
        readonly Dictionary<string, object> functions = new Dictionary<string, object>(StringComparer.Ordinal);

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
            raw.Add("component", "take", "i:", c =>
            {
                c.Memory.Write(c.Int(0), new ReadOnlySpan<byte>(said, 0, length));
                return 0;
            });
            raw.Add("component", "object", "iii:l", Object);
            string[] names = component.Module.ImportNames;
            for (int i = 0, resources = 0; i < names.Length; i += 2)
            {
                string where = names[i],
                    name = names[i + 1];
                // What plugins for WASI ask for has short names.
                if (where.Length > 0 && where.IndexOf(':') < 0)
                    continue;
                imports.Items.TryGetValue(ComponentImports.Key(where, name), out object found);
                if (name.StartsWith("[resource-drop]", StringComparison.Ordinal))
                {
                    int its = ++resources;
                    raw.Add(where, name, "i:", c =>
                    {
                        object thing = Take(c.Int(0), its, true);
                        (found as Action<object>)?.Invoke(thing);
                        return 0;
                    });
                }
                else if (found is Func<HostCall, object> f)
                    raw.Add(where, name, "iiii:", c => FromComponent(f, c));
                else if (imports.MissingFunctionsTrap)
                    raw.Add(where, name, "iiii:", c =>
                        throw ComponentTasks.Trap("nothing gives the function " + where + "#" + name)
                    );
                else
                    throw new WasmTrap(
                        TrapKind.Unlinkable,
                        "unknown import: " + where + "#" + name + ". ComponentImports.Add has to give it"
                    );
            }
            // Its start functions may call C# already.
            Tasks.Instance = Instance = new Instance(component.Module, raw, store);
            type = ComponentTasks.Its(Instance, "task type", "iii:i");
            isPlain = Instance.Export("task none") != null;
            foreach (string name in component.Module.ExportNames)
                if (Instance.Export(name) is Global words)
                    functions[Key(name)] = words;
        }

        // ---- calls

        // The place of its words in the module, or null.
        object Find(string name)
        {
            functions.TryGetValue(Key(name), out object words);
            return words;
        }

        static string Key(string name)
        {
            int at = name.IndexOf('#');
            return at < 0 ? name : ComponentImports.Key(name.Substring(0, at), name.Substring(at + 1));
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

        /// <summary>A call that can take many frames. Nothing runs before <see cref="TaskCall.Run"/>, which also says when an argument is wrong; do not change arrays among the arguments before it is done. Several may be open at a time. In a component without async functions the one that began last goes on first.</summary>
        public ComponentCall Begin(string name, params object[] arguments)
        {
            return Begin(name, arguments, ComponentTasks.Starts);
        }

        /// <summary>Calls a function. For the types of values see <see cref="HostCall.Arguments"/>.</summary>
        /// <returns>The result, or null when there is none.</returns>
        public object Call(string name, params object[] arguments)
        {
            // In the middle of another call it runs now and to its end. So it can when no function of the component is async, and that is faster than a turn of the scheduler.
            if (Tasks.IsRunning || isPlain && Tasks.CanEnter)
            {
                ComponentCall here = Begin(name, arguments, ComponentTasks.StartsHere);
                return here.Error == null ? here.Result : throw here.Error;
            }
            ComponentCall one = Begin(name, arguments);
            // It comes back early when an older call is done.
            long all = Store.MostSteps,
                before = Tasks.Steps,
                left = all;
            while (!one.Run(left))
            {
                if (one.IsWaiting)
                    throw new InvalidOperationException("the component waits for a function of C#: call it with Begin");
                // Coming back costs C# something too, and a module can do it at each step.
                all -= 100;
                if ((left = all - (Tasks.Steps - before)) <= 0)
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
            try
            {
                return Call(RunName) is Case one && one.Index == 1 ? 1 : 0;
            }
            catch (WasmTrap e) when (e.Kind == TrapKind.Exit)
            {
                return e.Code;
            }
        }

        /// <summary>The function of a program, for <see cref="Begin(string, object[])"/>.</summary>
        public string RunName
        {
            get { return Has("wasi:cli/run@0.3.0#run") ? "wasi:cli/run@0.3.0#run" : "wasi:cli/run@0.2.0#run"; }
        }

        // How many turns from a component to C# this thread is in, whatever component and store: all of them share its stack.
        [ThreadStatic]
        static int turns;

        // One turn: how many of them fit on a stack decides this method, so all that comes before and after stands in others.
        long FromComponent(Func<HostCall, object> f, Call c)
        {
            HostCall call = Heard(c);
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
            finally
            {
                turns--;
                if (!isRight)
                    call.End();
            }
            // The function may have called the component and taken its error for itself.
            Tasks.MustLive();
            if (!call.IsLater)
                call.Result = gave;
            return 0;
        }

        HostCall Heard(Call c)
        {
            var call =
                Tasks.Look(c.Int(0)) as HostCall
                ?? throw ComponentTasks.Trap("the module names a call that is not there");
            call.Core = c;
            call.Words = c.Int(3);
            call.Arguments = Hear(c.Memory, (uint)c.Int(1) | (long)c.Int(2) << 32) as object[] ?? new object[0];
            call.Lent = lent;
            return call;
        }

        // ---- resources and streams

        /// <summary>Lets go of a resource that a component gave to C#.</summary>
        public void Drop(ComponentResource resource)
        {
            if (resource.Of != this)
                throw new InvalidOperationException("a resource of another component");
            if (resource.IsGone || !resource.IsOwned)
                throw new InvalidOperationException("the resource is gone, or was only borrowed");
            if (resource.Lends > 0)
                throw new InvalidOperationException("the resource is lent to a call that runs");
            Tasks.MustLive();
            resource.IsGone = true;
            Tasks.Want(ComponentStream.Drops, resource.Type, resource.Thing);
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
                throw new ArgumentException("the type there is no stream and no future");
            var reader = new ComponentStream(this, true, its < 0);
            writer = new ComponentStream(this, false, its < 0);
            Tasks.Want(ComponentStream.Pairs, reader.Id, its);
            Tasks.Want(ComponentStream.With, writer.Id, 0);
            return reader;
        }

        // An object of the game that the component names. isForGood: it gives it back, or lets go of it.
        object Take(int number, int its, bool isForGood)
        {
            // The component says which one, and which resource it is.
            var one = Tasks.Look(number) as Held;
            if (one == null || one.Type != its)
                throw ComponentTasks.Trap("no such resource of the game");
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

        // What the module asks of a value that the game said, see game.c.
        long Object(Call c)
        {
            int how = c.Int(2) & 15,
                its = c.Int(1);
            // A new call of the game, or a stream that a component gives to it.
            if (how == 6)
            {
                var call = new HostCall { One = this };
                return call.Id = Tasks.Keep(call);
            }
            if (how == 7)
                return new ComponentStream(this, true, its != 0).Id;
            object v = (uint)c.Int(0) < (uint)count ? values[c.Int(0)] : null;
            string why = null;
            if (how == 5)
                why =
                    "the component wants "
                    + Encoding.UTF8.GetString(c.Memory.Read(its, (int)((uint)c.Int(2) >> 4)))
                    + " and got "
                    + (v == null ? "null" : v.GetType().Name);
            else if (how == 4)
            {
                if (v is ComponentStream s && s.One == this && s.IsFree)
                    return s.Id;
                why = "not a stream or future of this component, or not free";
            }
            // Bit 0: only lent. Bit 1: an object of the game.
            else if (how > 1)
            {
                if (v != null)
                {
                    var one = new Held
                    {
                        Of = v,
                        Type = its,
                        IsLoan = how == 3,
                    };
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
                else if (given.Type != its || given.IsGone || how == 0 && !given.IsOwned)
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
            wrong = new ArgumentException(why);
            return -1;
        }

        // ---- values, as plugins/components/join/game.c has them

        // How many bytes the module has to take.
        internal long Say(object v, ComponentCall call = null)
        {
            length = count = 0;
            values = new object[16];
            begins = call;
            Put(v);
            return length;
        }

        // Room for so many bytes more.
        void Room(int more)
        {
            length += more;
            if (length > said.Length)
                Array.Resize(ref said, Math.Max(length, said.Length * 2));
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
                Put(Text, text.Length);
                Put(text);
            }
            else if (v is Array all)
            {
                // The type of its numbers is that of the first one.
                int kind = v is object[] || all.Length == 0 ? 0 : (int)Convert.GetTypeCode(all.GetValue(0)) - 4;
                if (kind > 0 && kind <= F64)
                {
                    var bytes = v as byte[];
                    if (bytes == null)
                        Buffer.BlockCopy(all, 0, bytes = new byte[Buffer.ByteLength(all)], 0, bytes.Length);
                    Put(Numbers + kind, all.Length);
                    Put(bytes);
                    return;
                }
                Put(List, all.Length);
                for (int i = 0; i < all.Length; i++)
                    Put(all.GetValue(i));
            }
            else if (v is Case one)
            {
                Put(Variant, one.Index);
                Put(one.Index < 0 ? one.Name : null);
                Put(one.Value);
            }
            else if (v is bool yes)
                Put(Bool, yes ? 1 : 0);
            else if (v is float f)
                Put(F32, Bits.Of(f));
            else if (v is double d)
                Put(F64, Bits.Of(d));
            else if (v is ulong x)
                Put(S64, (long)x);
            else if (v is IConvertible n)
                Put(S64, n.ToInt64(null));
            else
                Put(v == null ? Nothing : Other, 0);
        }

        void Hold(long bytes)
        {
            Taken += bytes;
            if (Taken > Most)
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
                throw new WasmTrap(TrapKind.Trap, "the module says something that is no value", e);
            }
        }

        object Get()
        {
            int what = heard[at];
            long x = BitConverter.ToInt64(heard, at + 1);
            at += 9;
            switch (what)
            {
                case Bool:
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
                case Char:
                    return (int)x;
                case 6:
                    return (uint)x;
                case S64:
                    return x;
                case 8:
                    return (ulong)x;
                case F32:
                    return Bits.Float(x);
                case F64:
                    return Bits.Double(x);
                case Nothing:
                    return null;
                case Own:
                case Borrow:
                {
                    var its = new ComponentResource
                    {
                        Of = this,
                        Type = (int)(x >> 32),
                        Thing = (int)x,
                        IsOwned = what == Own,
                    };
                    if (what == Borrow)
                        lent = new Loan { Of = its, Next = lent };
                    return its;
                }
                case Own + OfGame:
                case Borrow + OfGame:
                    return Take((int)x, (int)(x >> 32), what == Own + OfGame);
                case Stream_:
                    return Tasks.Look((int)x) as ComponentStream ?? throw ComponentTasks.Trap("no such stream");
            }
            // Each of what follows takes a byte at least, and no type is deeper than 100.
            if ((ulong)x > (ulong)(heard.Length - at) || ++deep > 110)
                throw ComponentTasks.Trap("the module says something that is no value");
            object r;
            if (what == Text)
                r = Encoding.UTF8.GetString(heard, (at += (int)x) - (int)x, (int)x);
            else if (what == Variant)
            {
                var name = Get() as string;
                r = new Case((int)x, Get(), name);
            }
            else if (what == List)
            {
                Hold(x * 40);
                var all = new object[x];
                for (int i = 0; i < all.Length; i++)
                    all[i] = Get();
                r = all;
            }
            else
            {
                Array all = New(what - Numbers, (int)x);
                int bytes = Buffer.ByteLength(all);
                Buffer.BlockCopy(heard, at, all, 0, bytes);
                at += bytes;
                r = all;
            }
            deep--;
            return r;
        }

        static Array New(int kind, int count)
        {
            return kind == 1 ? new sbyte[count]
                : kind == 2 ? new byte[count]
                : kind == 3 ? new short[count]
                : kind == 4 ? new ushort[count]
                : kind == 5 ? new int[count]
                : kind == 6 ? new uint[count]
                : kind == S64 ? new long[count]
                : kind == 8 ? new ulong[count]
                : kind == F32 ? (Array)new float[count]
                : new double[count];
        }
    }

    /// <summary>A call into a component that can stop in the middle and go on later, such as in the next frame. See <see cref="ComponentInstance.Begin(string, object[])"/>.</summary>
    public sealed class ComponentCall : TaskCall
    {
        readonly ComponentInstance one;
        readonly object[] arguments;

        // What the component has of the game until it is over.
        internal Loan Lent;

        /// <summary>What the function gave, when it is done.</summary>
        public new object Result { get; private set; }

        internal ComponentCall(ComponentInstance one, object[] arguments)
            : base(one.Tasks)
        {
            this.one = one;
            this.arguments = arguments;
        }

        internal override long Give(int i)
        {
            try
            {
                return one.Say(arguments, this);
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                // That ends nothing but this call, which did not begin yet.
                Error = e;
                one.Tasks.Free(Id);
                return -1;
            }
        }

        internal override void Hear(int what, long x)
        {
            one.EndLoans(Lent);
            if (what == 1)
                Error = one.Wrong;
            else
                Result = one.Hear(one.Instance.Memory, x);
            base.Hear(what, 0);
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
        // What C# can want, beside the two of ComponentTasks: a new pair, by its reader and then its writer, values, room for values, the end of an end, and the end of a resource.
        internal const int Pairs = 3,
            With = 4,
            Reads = 5,
            Writes = 6,
            Closes = 7,
            Drops = 8;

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

        // Whether a component may have it.
        internal bool IsFree
        {
            get { return reads && !isOver && !isAsked && got == null; }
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

        void Need(bool toRead)
        {
            if (isOver)
                throw new InvalidOperationException("the stream was closed or given away");
            if (reads != toRead)
                throw new InvalidOperationException(toRead ? "this end writes" : "this end reads");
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
                One.Tasks.Want(Reads, Id, this.most);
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
            if (isFuture && list.Length != 1)
                throw new ArgumentException("a future has one value");
            unsent = list;
            One.Tasks.Want(Writes, Id, 0);
            return IsBusy || !isClosed;
        }

        /// <summary>Says that nothing more is read or written. A future has to be written before, and ends when its value is taken.</summary>
        public void Close()
        {
            if (isOver)
                return;
            if (isFuture && !reads && !isClosed && unsent == null)
                throw new InvalidOperationException("a future needs its value before it is closed");
            One.Tasks.MustLive();
            isOver = isClosed = true;
            got = null;
            One.Tasks.Want(Closes, Id, 0);
        }

        internal override long Give(int i)
        {
            try
            {
                return One.Say(unsent);
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                wrong = e;
                unsent = null;
                return -1;
            }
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
                wrong = One.Wrong;
            unsent = null;
            if (!reads)
                return;
            isAsked = false;
            // The other end can be gone before the game took what came last.
            if (x == 0)
                return;
            got = One.Hear(One.Instance.Memory, x) as Array;
            if (got == null || got.Length > most)
                throw ComponentTasks.Trap("a stream of the component gives more than there is");
        }
    }
}
#endif
