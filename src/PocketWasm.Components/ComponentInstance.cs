#if WASM_COMPONENTS
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace PocketWasm
{
    /// <summary>What a function of C# sees of a call that a component makes.</summary>
    public sealed class HostCall
    {
        readonly Tasks tasks;
        readonly CType type;

        // What counts for the arguments while the result has not come.
        internal long Held;

        // Whether the result comes later, and has come.
        internal bool IsLater;
        volatile bool isDone;
        internal object Result;

        /// <summary>The arguments: bool, byte to ulong, float, double, a char as int, string, byte[] and other arrays of numbers, object[] for any other list, for a record and a tuple, <see cref="Case"/>, null or the value for an option, uint for flags, <see cref="ComponentResource"/> or your own object for a resource.</summary>
        public object[] Arguments { get; }

        /// <summary>An argument.</summary>
        public object this[int i]
        {
            get
            {
                // A component of a stranger says itself what it gives.
                if ((uint)i >= (uint)Arguments.Length)
                    Fail.Trap("the component gives a C# function fewer arguments than it needs");
                return Arguments[i];
            }
        }

#if !WASM_NO_ASYNC
        internal bool WasGivenUp;

        // Whether the game knows that.
        internal volatile bool IsHeard;

        /// <summary>Whether the component does not want the result any more. Until the game asks this, or gives a result all the same, the arguments count for <see cref="Limits.Bytes"/>: nobody else knows how long the game keeps them.</summary>
        public bool IsCancelled
        {
            get { return WasGivenUp && (IsHeard = true); }
        }
#endif

        internal HostCall(Tasks tasks, CType type, object[] arguments)
        {
            this.tasks = tasks;
            this.type = type;
            Arguments = arguments;
        }

        internal bool IsDone
        {
            get { return isDone; }
        }

        internal object Run(Func<HostCall, object> f)
        {
            tasks.InGame = true;
            try
            {
                object r = f(this);
                tasks.InGame = false;
                return r;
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
        }

        /// <summary>Says that the result comes later: what the function returns does not count then. Give it with <see cref="Done"/>. The component waits, or goes on with something else.</summary>
        public HostCall Later()
        {
            IsLater = true;
            return this;
        }

        /// <summary>Gives the result. May come from another thread.</summary>
        public void Done(object result = null)
        {
            if (isDone)
                throw new InvalidOperationException("the result is there already");
            Result = result;
            isDone = true;
        }

        /// <summary>Takes fuel for work whose size the component chose.</summary>
        public void Spend(long steps)
        {
            if (steps < 0)
                Fail.Trap("a length below zero");
            tasks.Store.Spend(steps);
        }

#if !WASM_NO_ASYNC
        /// <summary>The two ends of a new stream or future for the result of this function: the component gets what this gives, and the game writes into <paramref name="writer"/>.</summary>
        /// <param name="at">Where its type stands when the result is a tuple, or -1 when it is the result itself.</param>
        public ComponentStream Stream(int at, out ComponentStream writer)
        {
            return ComponentStream.Pair(tasks, type.Result, at, out writer);
        }
#endif
    }

    /// <summary>What a component may use: functions of C#, and what other components give.</summary>
    public sealed class ComponentImports
    {
        // By the interface and the name: a function, a resource or an instance.
        readonly Dictionary<string, object> items = new Dictionary<string, object>(NameHash.Compare);

        /// <summary>With this a function that nobody gives is no error until the component calls it.</summary>
        public bool MissingFunctionsTrap;

        // Versions that work together have one name: 0.2.1 and 0.2.6 are both 0.2, 1.2.3 and 1.4.0 are both 1.
        internal static string Track(string name)
        {
            int at = name.IndexOf('@');
            if (at < 0 || name.IndexOf('-', at) >= 0)
                return name;
            int from = at + 1;
            for (; ; )
            {
                int dot = name.IndexOf('.', from);
                if (dot < 0)
                    return name;
                if (dot - from != 1 || name[from] != '0')
                    return name.Substring(0, dot);
                from = dot + 1;
            }
        }

        static string Key(string where, string name)
        {
            return where == null ? name : Track(where) + "#" + name;
        }

        /// <summary>Gives a function that a component imports by itself, outside of an interface.</summary>
        public ComponentImports Add(string name, Func<HostCall, object> function)
        {
            return Add(null, name, function);
        }

        /// <summary>Gives a function of an interface, such as Add("game:host/log@1.0.0", "say", c => { Say((string)c[0]); return null; }). Versions that work together are the same.</summary>
        public ComponentImports Add(string @interface, string name, Func<HostCall, object> function)
        {
            items[Key(@interface, name)] = function ?? throw new ArgumentNullException(nameof(function));
            return this;
        }

        /// <summary>Gives functions of C# as modules see them for an interface: those that <paramref name="functions"/> has for the module of this name. They take places in memory, so nothing is copied; the types of the interface have to fit when a component calls them.</summary>
        public ComponentImports Add(string @interface, Imports functions, string module)
        {
            items[Track(@interface)] = new Plain { Functions = functions, Module = module };
            return this;
        }

        sealed class Plain
        {
            public Imports Functions;
            public string Module;
        }

        /// <summary>Says what happens when a component lets go of a resource that C# made: the object that a function gave for it.</summary>
        public ComponentImports AddResource(string @interface, string name, Action<object> dropped = null)
        {
            items[Key(@interface, name)] = new Resource { Dropped = dropped ?? Fixed.Nothing };
            return this;
        }

        /// <summary>Gives all that another component of the same store exports.</summary>
        public ComponentImports Add(ComponentInstance other)
        {
            for (int i = 0; i < other.Exports.Count; i++)
                items[Track(other.Exports.Name(i))] = other;
            return this;
        }

        internal Thing Find(string name, Thing wanted, Tasks tasks, Budget budget)
        {
            budget.Pay(wanted.Type?.Weight ?? 0);
            items.TryGetValue(Track(name), out object found);
            if (found is ComponentInstance other)
            {
                if (other.Store != tasks.Store)
                    Fail.Unlinkable("a component of another store gives " + name);
                budget.Pay(other.Exports.Weight);
                Thing its = other.Export(Track(name));
#if !WASM_NO_VALIDATOR
                if (!CType.Fits(its, wanted, CType.Unknown(wanted.Own, null)))
                    Fail.Unlinkable("incompatible import type: " + name);
#endif
                return its;
            }
            if (wanted.Sort == Sort.Func)
                return Function(null, name, wanted.Type, tasks);
            if (wanted.Sort == Sort.Type)
            {
                if (wanted.Own == null)
                    return wanted;
                return new Thing(Sort.Type, CType.For(Its(name, found, tasks, budget)));
            }
            if (wanted.Sort != Sort.Instance)
            {
                Fail.Unlinkable("unknown import: " + name);
                return null;
            }
            // An interface of C#: its resources first, because the types of its functions name them.
            Map known = CType.Unknown(wanted.Own, null);
            for (int i = 0; i < wanted.Type.Exports.Count; i++)
            {
                string one = wanted.Type.Exports.Name(i);
                // Here and below each of them is looked for with the name of the interface before its own.
                budget.Pay(name.Length + one.Length >> 2);
                CType type = wanted.Type.Exports[i].Type;
                if (
                    type == null
                    || type.Kind != Kind.Resource
                    || !known.Has(type.Resource)
                    || known[type.Resource] != null
                )
                    continue;
                string key = Key(name, one);
                items.TryGetValue(key, out object its);
                known[type.Resource] = Its(key, its, tasks, budget);
            }
            var all = new Bag();
            Bag types = new Copy(known, null).Of(wanted.Type.Exports);
            for (int i = 0; i < types.Count; i++)
            {
                string one = types.Name(i);
                Thing its = types[i];
                if (its.Sort != Sort.Func && its.Sort != Sort.Type)
                    Fail.Unlinkable("unknown import: " + name + "#" + one);
                all.Add(
                    one,
                    its.Sort == Sort.Type ? its
                        : found is Plain plain ? Raw(plain, name, one, its.Type, tasks)
                        : Function(name, one, its.Type, tasks)
                );
            }
            return new Thing(Sort.Instance, CType.Giving(all));
        }

        // The resource that the game gave by this name. One of which it said nothing is the same for all components of a store, and nothing of it gets into this list: other stores have it too.
        static Resource Its(string key, object found, Tasks tasks, Budget budget)
        {
            if (found != null)
            {
                if (!(found is Resource))
                    Fail.Unlinkable("the game gives something else than a resource with the name " + key);
                return (Resource)found;
            }
            Thing one = tasks.Resources.Find(key);
            if (one == null)
            {
                budget.Take(200 + key.Length * 2L);
                tasks.Resources.Add(key, one = new Thing(Sort.Type, null, new Resource { Dropped = Fixed.Nothing }));
            }
            return (Resource)one.Real;
        }

        Thing Function(string where, string name, CType type, Tasks tasks)
        {
            items.TryGetValue(Key(where, name), out object found);
            var f = found as Func<HostCall, object>;
            if (f == null)
            {
                if (!MissingFunctionsTrap)
                    Fail.Unlinkable("unknown import: " + Full(where, name) + ". ComponentImports.Add has to give it");
                f = c =>
                {
                    tasks.InGame = false;
                    Fail.Trap("nothing gives the function " + Full(where, name));
                    return null;
                };
            }
            return new Thing(Sort.Func, type, new ComponentFunction { Type = type, Host = f });
        }

        // Only for an error: of a thousand functions each would keep the name of its interface.
        static string Full(string where, string name)
        {
            return where == null ? name : where + "#" + name;
        }

        Thing Raw(Plain plain, string where, string name, CType type, Tasks tasks)
        {
            var wanted = new Item
            {
                Kind = ExternKind.Function,
                Module = plain.Module,
                Name = name,
                Function = Letters.Parse(type.Flatten(true, false, false, false)),
            };
            // Alone, so a component needs what it asks for too.
            var f = (Function)plain.Functions.Find(tasks.Store, wanted, new[] { wanted }, out _);
            return new Thing(Sort.Func, type, new ComponentFunction { Type = type, Raw = f });
        }
    }

    /// <summary>A component that runs, with its modules. Its functions have names such as "add", or "game:plugin/shop@1.0.0#buy" when an interface has them.</summary>
    public sealed class ComponentInstance
    {
        public readonly ComponentFile File;

        /// <summary>Where it lives. A component that uses another one shares its store.</summary>
        public readonly Store Store;
        internal readonly Bag Exports;
        readonly Tasks tasks;

        /// <summary>Links a component and starts its modules. After an error of a component nothing of its store runs any more, so give strangers stores of their own.</summary>
        public ComponentInstance(ComponentFile component, ComponentImports imports = null, Store store = null)
        {
            File = component ?? throw new ArgumentNullException(nameof(component));
            Store = store ?? new Store();
            tasks = Tasks.Of(Store);
            tasks.MustLive();
            Thread was = tasks.Current;
            try
            {
                tasks.Deep = 0;
                Store.Refuel();
                Inst inst = tasks.Enter(new Inst(tasks));
                var budget = new Budget(component.Root.Bytes.Length, 0, Store);
                imports = imports ?? new ComponentImports();
                var scope = new Scope(component.Root, null, budget, inst, (name, wanted) =>
                    imports.Find(name, wanted, tasks, budget)
                );
                scope.Run();
                Exports = scope.Exports;
            }
            catch (WasmTrap e)
            {
                // What was not even linked has done nothing.
                if (e.Kind >= TrapKind.Trap)
                    tasks.IsDead = true;
                throw;
            }
            // IL2CPP of Unity 2022.3 also asks this filter about what the catch above throws on.
            catch (Exception e) when (!tasks.InGame && !(e is WasmTrap))
            {
                throw Store.Converted(e);
            }
            finally
            {
                tasks.Current = was;
                tasks.InGame = false;
            }
        }

#if !WASM_NO_SERVICES
        /// <summary>Links a program and the components that make its interfaces from <paramref name="services"/>, which stand between them: plugins/components. A program of WASI 0.3 may need the one for 0.2 too. Then call <see cref="RunProgram"/>, or <see cref="Begin"/> with <see cref="RunName"/>.</summary>
        /// <param name="imports">What else the program may use. This adds the interfaces to it.</param>
        public static ComponentInstance Start(
            Services services,
            ComponentFile program,
            ComponentFile[] between,
            ComponentImports imports = null,
            Limits limits = null
        )
        {
            var store = new Store(limits);
            Imports all = services.AddTo(new Imports());
            ComponentImports functions = new ComponentImports()
                .Add("app:services/raw", all, "app")
                .Add("app:services/async-raw", all, "app")
                .Add("app:services/sockets", all, "sockets")
                .Add("app:services/async-sockets", all, "sockets");
            imports = imports ?? new ComponentImports();
            foreach (ComponentFile one in between)
                imports.Add(new ComponentInstance(one, functions, store));
            return new ComponentInstance(program, imports, store);
        }
#endif

        // By the name that versions which work together have in common.
        internal Thing Export(string track)
        {
            for (int i = Exports.Count - 1; i >= 0; i--)
                if (ComponentImports.Track(Exports.Name(i)) == track)
                    return Exports[i];
            return null;
        }

        // A function by its name, with # behind the interface, whose version may be another one that works together with it. Null when there is none.
        ComponentFunction Find(string name)
        {
            int at = name.IndexOf('#');
            Bag bag = Exports;
            if (at >= 0)
            {
                Thing its = Export(ComponentImports.Track(name.Substring(0, at)));
                bag = its?.Sort == Sort.Instance ? its.Type.Exports : null;
                name = name.Substring(at + 1);
            }
            return bag?.Find(name)?.Real as ComponentFunction;
        }

        /// <summary>Whether it gives a function of this name.</summary>
        public bool Has(string name)
        {
            return Find(name) != null;
        }

        /// <summary>Calls a function. For the types of values see <see cref="HostCall.Arguments"/>.</summary>
        /// <returns>The result, or null when there is none.</returns>
        public object Call(string name, params object[] arguments)
        {
            ComponentCall call = Begin(name, arguments);
            call.Finish();
            return call.Result;
        }

        /// <summary>A call that can take many frames. Nothing runs before <see cref="ComponentCall.Run"/>. Several may be open at a time, and wait for each other.</summary>
        public ComponentCall Begin(string name, params object[] arguments)
        {
            ComponentFunction f = Find(name);
            if (f == null)
                Fail.Unlinkable("the component exports no function " + name);
            tasks.MustLive();
            return new ComponentCall(tasks, f, arguments);
        }

#if !WASM_NO_ASYNC
        /// <summary>The two ends of a new stream or future for a parameter of a function: call it with what this gives, and write into <paramref name="writer"/>.</summary>
        /// <param name="parameter">Which one, from 0 on.</param>
        public ComponentStream Stream(string name, int parameter, out ComponentStream writer)
        {
            ComponentFunction f = Find(name);
            if (f == null)
                Fail.Unlinkable("the component exports no function " + name);
            return ComponentStream.Pair(tasks, f.Type, parameter, out writer);
        }
#endif

        /// <summary>Goes on for about so many steps with what calls left behind that are done already, such as a task that still writes. Says whether nothing is left that could go on now. A call does this too while it runs.</summary>
        public bool Run(long steps)
        {
            tasks.MustLive();
            tasks.MustNotRun();
            return tasks.Loop(() => tasks.IsIdle, ref steps, true);
        }

        /// <summary>Runs a program: the function run of the interface wasi:cli/run. Gives the number that it ends with. A program runs once.</summary>
        public int RunProgram()
        {
            int code;
            try
            {
                code = Code(Call(RunName));
            }
            catch (WasmTrap e) when (e.Kind == TrapKind.Exit)
            {
                code = e.Code;
            }
#if !WASM_NO_SERVICES
            catch
            {
                Store.End(false);
                throw;
            }
            Store.End(true);
#endif
            return code;
        }

        /// <summary>The function of a program, for <see cref="Begin"/>.</summary>
        public string RunName
        {
            get { return Has("wasi:cli/run@0.3.0#run") ? "wasi:cli/run@0.3.0#run" : "wasi:cli/run@0.2.0#run"; }
        }

        static int Code(object result)
        {
            return result is Case one && one.Index == 1 ? 1 : 0;
        }

        /// <summary>Lets go of a resource that a component gave to C#.</summary>
        public void Drop(ComponentResource resource)
        {
            string problem =
                resource.Handle.Type.Home.Tasks != tasks ? "a resource of another store" : resource.Problem(true);
            if (problem != null)
                throw new InvalidOperationException(problem);
            tasks.MustLive();
            resource.IsGone = true;
            new ComponentCall(tasks, resource).Finish();
        }
    }

    /// <summary>A call into a component that can stop in the middle and go on later, such as in the next frame. See <see cref="ComponentInstance.Begin"/>.</summary>
    public sealed class ComponentCall
    {
        readonly Tasks tasks;
        Thread first;
        bool hasResult,
            hasBegun,
            isStopped;

        /// <summary>Whether it came to its end.</summary>
        public bool IsDone { get; private set; }

        /// <summary>What the function gave, when it is done.</summary>
        public object Result { get; private set; }

        /// <summary>Whether nothing can go on now, because a component waits for a function of C#, or for a stream that the game writes or reads.</summary>
        public bool IsWaiting { get; private set; }

        internal ComponentCall(Tasks tasks, ComponentFunction f, object[] arguments)
        {
            this.tasks = tasks;
            Begin(() =>
                tasks.Call(
                    f,
                    () => arguments,
                    result =>
                    {
                        Result = result;
                        hasResult = true;
                    },
                    task =>
                    {
                        if (hasResult)
                            IsDone = true;
                        else
                            tasks.Block(() => hasResult, () => IsDone = true);
                    },
                    true
                )
            );
        }

        internal ComponentCall(Tasks tasks, ComponentResource resource)
        {
            this.tasks = tasks;
            Begin(() => tasks.Drop(resource.Handle.Type, resource.Handle.Rep, () => IsDone = true));
        }

        void Begin(Action then)
        {
            first = tasks.New(null, null);
            first.Then = () =>
            {
                hasBegun = true;
                then();
            };
            tasks.Later(first);
        }

        /// <summary>Goes on for about so many steps, and says whether it is done.</summary>
        public bool Run(long steps)
        {
            if (IsDone)
                return true;
            if (isStopped)
                throw new InvalidOperationException("the call was stopped");
            tasks.MustLive();
            tasks.MustNotRun();
            return Loop(ref steps, true);
        }

        /// <summary>Gives it up. When it did not begin yet, that is all. Else everything in the store ends as after an error, and the store gets the memory of what stands still back: nobody knows in the middle of what it stands.</summary>
        public void Stop()
        {
            if (IsDone || isStopped)
                return;
            if (!tasks.IsDead)
            {
                tasks.MustNotRun();
                if (hasBegun)
                    tasks.Stop();
                else
                    tasks.Forget(first);
            }
            isStopped = true;
        }

        bool Loop(ref long steps, bool sliced)
        {
            bool done = tasks.Loop(() => IsDone, ref steps, sliced);
            IsWaiting = !done && steps > 0;
            return done;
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

        // To the end, on the fuel for one call.
        internal void Finish()
        {
            if (tasks.Store.IsBusy)
            {
                // A function of C# that a component called calls one itself.
                Thread was = tasks.Current;
                bool inGame = tasks.InGame;
                tasks.Current = null;
                tasks.InGame = false;
                try
                {
                    tasks.Inside(() => IsDone);
                }
                finally
                {
                    tasks.Current = was;
                    tasks.InGame = inGame;
                }
                return;
            }
            long steps = long.MaxValue;
            if (!Loop(ref steps, false))
                throw new InvalidOperationException("the component waits for a function of C#: call it with Begin");
        }
    }
}
#endif
