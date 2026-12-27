// Runs the functions of a module that plugins/components/join made of a component. A game that knows the few functions of a component with async, or runs programs for WASI 0.3, needs only this file, and a module that was made for that (join.mjs --known). ConvertedComponent.cs reads values of any type and needs this file too.
#if !WASM_NO_PAUSE && !WASM_NO_STACKS
using System;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace WasmCore.Converted
{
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
    public sealed class ComponentTasks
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

        // The function of the module that C# calls: with 0 it is a stack, with 1 the scheduler, and with 2 it only asks what C# wants.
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

        // The rest of what the module can ask for. ConvertedComponent.cs has it.
        internal HostFunction More;

        // All that the module asks of C#, see plugins/components/join/tasks.c.
        long Ask(Call c)
        {
            int a = c.Int(1),
                b = c.Int(2);
            switch (c.Int(0))
            {
                case 0:
                    return stacks.New(task ?? throw Lie(), 0);
                // Nobody can go on.
                case 1:
                    if (a == 3 && asked == wanted)
                        throw Trap("deadlock detected: event loop cannot make further progress");
                    idle = c.Wait();
                    stands = a != 2;
                    return 0;
                // What C# wants next.
                case 2:
                    while (asked != wanted)
                    {
                        long want = wants[asked++];
                        TaskCall one = (want & 15) == 1 ? Look((int)want >> 4) as TaskCall : null;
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
                    store.Take(i * 100L, "handles");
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

        // what: 1, the call with this number begins. 2, it begins now and runs to its end. ConvertedComponent.cs has more.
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

        /// <summary>A call of a function by its name in the module, such as wasi:cli/run@0.3.0#run. Nothing runs before <see cref="TaskCall.Run"/>.</summary>
        /// <param name="registers">The arguments as the canonical ABI has them for a function without async: at most 16, or the place where all of them stand.</param>
        public TaskCall Begin(string name, params long[] registers)
        {
            var one = new TaskCall(this) { Registers = registers };
            Begin(one, Instance.Export(name), name, 1);
            return one;
        }

        // It gets its turn after those that began before.
        internal void Begin(TaskCall one, object there, string name, int how)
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
            HasCome = false;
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

    /// <summary>A call of <see cref="ComponentTasks"/>.</summary>
    public class TaskCall : ComponentThing
    {
        internal readonly ComponentTasks Tasks;
        internal long[] Registers;
        internal bool HasBegun;
        bool isDone;
        long result;

        // What was wrong with its arguments, or that it was stopped.
        internal Exception Error;

        /// <summary>Whether it came to its end.</summary>
        public bool IsDone
        {
            get { return isDone; }
        }

        /// <summary>The first register of the result, when it is done: for a function that gives a result without values 0 when it is good and 1 for an error.</summary>
        public long Result
        {
            get { return result; }
        }

        /// <summary>Whether it cannot go on before a function of the game gives its result, or the game writes or reads a stream that it has. Then ask again in the next frame.</summary>
        public bool IsWaiting
        {
            get { return Tasks.IsIdle; }
        }

        internal TaskCall(ComponentTasks tasks)
        {
            Tasks = tasks;
        }

        internal override long Give(int i)
        {
            return Registers[i];
        }

        internal override void Hear(int what, long x)
        {
            isDone = what == 0;
            result = x;
            Tasks.Free(Id);
        }

        /// <summary>Goes on for about so many steps, and says whether it is done.</summary>
        public bool Run(long steps)
        {
            if (!IsDone && Error == null)
                Tasks.Run(steps);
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
                Tasks.Stop();
            Error = new InvalidOperationException("the call was stopped");
        }
    }
}
#endif
