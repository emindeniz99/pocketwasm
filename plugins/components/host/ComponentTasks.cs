// Runs the async functions of a module that plugins/components/join made of a component. ConvertedComponent.cs needs this file too, or the define WASM_NO_ASYNC. A game that knows the few functions of a component, or runs programs for WASI 0.3, needs only this one.
#if !WASM_NO_PAUSE && !WASM_NO_STACKS && !WASM_NO_ASYNC
using System;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace WasmCore.Converted
{
    /// <summary>
    /// The tasks of a component with async functions. Each call is one, with a stack of its own (<see cref="Stacks"/>). A function of the module resumes them and never ends.
    /// <para>Make it with the imports and the store of the module, then give it the <see cref="Instance"/>.</para>
    /// </summary>
    public sealed class ComponentTasks
    {
        readonly Stacks stacks;

        // The scheduler, a function of the module that never ends.
        Execution loop;
        Pending idle;
        bool isOver,
            isBroken,
            stands,
            isWanted;

        // Those that wait for their turn to begin, the oldest first. Those that run. Those that gave their result and call something more after it.
        TaskCall waits,
            calls,
            ended;

        // What this calls, each with its type. The names in the module have "task " in front.
        static readonly string[] s_Names = "loop=: wish=: stack=i: start=ii:i which=i: room=i:i".Split(' ');
        const int Loop = 0,
            Wish = 1,
            Stack = 2,
            Begins = 3,
            Which = 4,
            Room = 5;
        readonly Function[] its = new Function[s_Names.Length];
        Instance instance;

        /// <summary>The module that runs.</summary>
        public Instance Instance
        {
            get { return instance; }
            set
            {
                // Somebody may send a module that no converter made, or an older one.
                for (int i = 0; i < its.Length; i++)
                {
                    string[] one = s_Names[i].Split('=');
                    its[i] = value.Export("task " + one[0]) as Function;
                    if (its[i]?.Signature != one[1])
                        throw new WasmTrap(
                            TrapKind.Malformed,
                            "the function task "
                                + one[0]
                                + " is not that of this version of the converter: convert the component again"
                        );
                }
                instance = value;
            }
        }

        // How many ends of streams and futures the game has. A component may wait for one of them.
        internal int Open;

        // Hears of the call of C# whose result the component does not want any more, or that is over there, so that its number is free.
        internal Action<int, bool> Cancelled;

        // Does what C# kept until no call stands in the middle of something.
        internal Action Enters;

        /// <summary>Whether a module needs this.</summary>
        public static bool Has(Module module)
        {
            return Array.IndexOf(module.ExportNames, "task loop") >= 0;
        }

        /// <summary>Adds the functions that the tasks need.</summary>
        public ComponentTasks(Imports imports, Store store)
        {
            stacks = new Stacks(store);
            stacks.AddTo(imports);
            imports.Add("component", "new", ":i", c =>
                stacks.New(its[Stack] ?? throw new WasmTrap(TrapKind.Trap, "a task before the module is there"), 0)
            );
            imports.Add("component", "enter", ":", Enter);
            imports.Add("component", "arguments", "i:i", Arguments);
            imports.Add("component", "returned", "iii:", Returned);
            imports.Add("component", "idle", "i:", Idle);
            imports.Add("component", "cancelled", "ii:", c =>
            {
                Cancelled?.Invoke(c.Int(0), c.Int(1) != 0);
                return 0;
            });
        }

        /// <summary>Whether everything stands still until a function of the game gives its result, or the game does something with a stream.</summary>
        public bool IsIdle
        {
            get { return idle != null && stands && !isWanted && waits == null; }
        }

        // Whether C# is in the middle of a call.
        internal bool IsRunning { get; private set; }

        // A slice can end in the middle of anything, such as the allocator of a component. C# may only come in where the scheduler gave its turn back, or from a function that a component calls.
        internal bool CanEnter
        {
            get { return IsRunning || loop == null || idle != null; }
        }

        // Asks the scheduler to call Enter before its next turn. This is the one function that may run while others stand anywhere.
        internal void Want()
        {
            isWanted = true;
            its[Wish].Call();
        }

        long Enter(Call c)
        {
            isWanted = false;
            Enters?.Invoke();
            while (waits != null)
            {
                TaskCall one = waits;
                waits = one.Next;
                Start(one, 0);
            }
            return 0;
        }

        void Start(TaskCall one, int isHere)
        {
            one.Next = calls;
            calls = one;
            var id = (int)its[Begins].Call(one.Words, isHere);
            // One that ran here got it from Arguments, and is over.
            if (isHere == 0)
                one.Id = id;
        }

        TaskCall Find(int id)
        {
            for (TaskCall one = calls; one != null; one = one.Next)
                if (one.Id == id)
                    return one;
            throw new WasmTrap(TrapKind.Trap, "no such call");
        }

        // The call begins to run. What the game gave wrong ends only this one.
        long Arguments(Call c)
        {
            // One that runs here comes in here before anybody knows its number.
            if (calls != null && calls.Id == 0)
                calls.Id = c.Int(0);
            TaskCall one = Find(c.Int(0));
            long[] registers;
            try
            {
                registers = one.Gives();
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                one.Error = e;
                return 0;
            }
            // Only now: what stands in the module may have moved.
            var at = (int)its[Room].Call(one.Id);
            for (int i = 0; i < registers.Length * 2; i++)
                Instance.Memory.WriteInt(at + i * 4, (int)(registers[i / 2] >> (i & 1) * 32));
            return 1;
        }

        long Returned(Call c)
        {
            TaskCall one = Find(c.Int(0));
            if (calls == one)
                calls = one.Next;
            else
            {
                TaskCall before = calls;
                while (before.Next != one)
                    before = before.Next;
                before.Next = one.Next;
            }
            int at = c.Int(1);
            if (one.Came != null)
                one.Came(at);
            else if (at != 0)
                one.Result = (uint)Instance.Memory.ReadInt(at) | (long)Instance.Memory.ReadInt(at + 4) << 32;
            one.IsDone = !one.IsLater;
            one.Next = ended;
            ended = one;
            return 0;
        }

        long Idle(Call c)
        {
            if (c.Int(0) == 0 && calls != null && waits == null && Open == 0)
                throw new WasmTrap(TrapKind.Trap, "deadlock detected: event loop cannot make further progress");
            idle = c.Wait();
            stands = c.Int(0) != 2;
            // What a function calls after its result was read is over too.
            for (; !stands && ended != null; ended = ended.Next)
                ended.IsDone = true;
            return 0;
        }

        // The function of C# that runs gives its result later. The component may give its call up, and names it with this number then.
        internal void Later(int number)
        {
            its[Which].Call(number);
        }

        // Does something with the module now. Only when CanEnter.
        internal void Do(Action what)
        {
            bool was = IsRunning,
                isRight = false;
            IsRunning = true;
            try
            {
                what();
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
                throw Over();
        }

        internal static WasmTrap Over()
        {
            return new WasmTrap(
                TrapKind.Trap,
                "cannot enter component instance: an error stopped the components of this store"
            );
        }

        /// <summary>A call of a function by its name in the module, such as wasi:cli/run@0.3.0#run. Nothing runs before <see cref="TaskCall.Run"/>.</summary>
        /// <param name="registers">The arguments as the canonical ABI has them for a function without async: at most 16, or the place where all of them stand.</param>
        public TaskCall Begin(string name, params long[] registers)
        {
            return Begin(New(name, () => registers));
        }

        internal TaskCall New(string name, Func<long[]> gives)
        {
            MustLive();
            var words = Instance.Export(name) as Global;
            if (words == null)
                throw new WasmTrap(TrapKind.Unlinkable, "the component exports no function " + name);
            return new TaskCall(this, words.Value, gives);
        }

        // It gets its turn after those that began before.
        internal TaskCall Begin(TaskCall one)
        {
            if (waits == null)
                waits = one;
            else
            {
                TaskCall last = waits;
                while (last.Next != null)
                    last = last.Next;
                last.Next = one;
            }
            return one;
        }

        // C# calls it in the middle of another call, so it runs now and to its end.
        internal void Here(TaskCall one)
        {
            // As Do, without the frames that it takes: the stack of the thread has to hold many of these inside of each other.
            bool was = IsRunning,
                isRight = false;
            IsRunning = true;
            try
            {
                Start(one, 1);
                isRight = true;
            }
            finally
            {
                IsRunning = was;
                isBroken |= !isRight;
            }
            if (one.Error != null)
                throw one.Error;
        }

        /// <summary>Goes on for about so many steps with all calls, also with what one left behind that is done already.</summary>
        public void Run(long steps)
        {
            // Before anything is touched, for this is a mistake of the game and no end of the component.
            if (IsRunning || Instance.Store.IsBusy)
                throw new InvalidOperationException("the component is running");
            MustLive();
            isOver = true;
            try
            {
                if (waits != null)
                    Want();
                IsRunning = true;
                Pending was = idle;
                idle = null;
                was?.Done();
                if ((loop = loop ?? its[Loop].Begin()).Run(steps))
                    throw new WasmTrap(TrapKind.Trap, "the scheduler of the module ended, so no converter made it");
                isOver = false;
            }
            finally
            {
                IsRunning = false;
                // After an error nothing runs again, and the store gets their memory back.
                if (isOver)
                    Stop();
            }
        }

        // The steps that all calls took until now.
        internal long Steps
        {
            get { return loop == null ? 0 : loop.Steps; }
        }

        // Nothing runs again.
        internal void Stop()
        {
            if (IsRunning)
                throw new InvalidOperationException("the component is running");
            isOver = true;
            idle = null;
            loop?.Stop();
            stacks.Stop();
            waits = calls = ended = null;
        }

        // Gives one up. False when it had begun: then the component stands in the middle of it.
        internal bool Forget(TaskCall one)
        {
            if (waits == one)
            {
                waits = one.Next;
                return true;
            }
            for (TaskCall before = waits; before != null; before = before.Next)
                if (before.Next == one)
                {
                    before.Next = one.Next;
                    return true;
                }
            return false;
        }
    }

    /// <summary>A call of <see cref="ComponentTasks"/>.</summary>
    public sealed class TaskCall
    {
        readonly ComponentTasks tasks;
        internal readonly long Words;
        internal readonly Func<long[]> Gives;
        internal int Id;
        internal TaskCall Next;

        // Gets the place of the registers with the result, or 0 for a call that has none. IsLater: the function calls something more after that.
        internal Action<int> Came;
        internal bool IsLater;

        // What was wrong with its arguments, or that it was stopped.
        internal Exception Error;

        /// <summary>Whether it came to its end.</summary>
        public bool IsDone { get; internal set; }

        /// <summary>The first register of the result, when it is done: for a function that gives a result without values 0 when it is good and 1 for an error.</summary>
        public long Result { get; internal set; }

        /// <summary>Whether it cannot go on before a function of the game gives its result. Then ask again in the next frame.</summary>
        public bool IsWaiting
        {
            get { return tasks.IsIdle; }
        }

        internal TaskCall(ComponentTasks tasks, long words, Func<long[]> gives)
        {
            this.tasks = tasks;
            Words = words;
            Gives = gives;
        }

        /// <summary>Goes on for about so many steps, and says whether it is done.</summary>
        public bool Run(long steps)
        {
            if (!IsDone && Error == null)
                tasks.Run(steps);
            if (Error != null)
                throw Error;
            return IsDone;
        }

        /// <summary>Gives it up. When it did not begin yet, that is all. Else the component ends as after an error, with all its calls, and the store gets their memory back: nobody knows in the middle of what they stand.</summary>
        public void Stop()
        {
            if (IsDone || Error != null)
                return;
            if (!tasks.Forget(this))
                tasks.Stop();
            Error = new InvalidOperationException("the call was stopped");
        }
    }
}
#endif
