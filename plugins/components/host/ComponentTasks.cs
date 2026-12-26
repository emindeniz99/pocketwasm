// Runs the async functions of a module that plugins/components/join made of a component. ConvertedComponent.cs needs this file too, or the define WASM_NO_ASYNC. A game that knows the few functions of a component, or runs programs for WASI 0.3, needs only this one.
#if !WASM_NO_PAUSE && !WASM_NO_ASYNC
using System;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace WasmCore.Converted
{
    /// <summary>
    /// The tasks of a component with async functions. Each call is one, with a stack of its own. The first stack is a function of the module that resumes the others and never ends.
    /// <para>Make it with the imports of the module, then give it the <see cref="Instance"/>.</para>
    /// </summary>
    public sealed class ComponentTasks
    {
        // A call that stands still in the middle. Stands: what its own call of resume or suspend waits for.
        sealed class Stack
        {
            public Execution Run;
            public Pending Stands;
            public int Number;
            public bool IsOpen;
        }

        // By their number less 1. Null where none is; no place below free is.
        Stack[] stacks = new Stack[4];
        int free;

        // The scheduler, and then who resumed whom. asks: which one goes on next, or the scheduler when one suspends itself.
        Stack[] open = new Stack[4];
        int count;
        Stack asks;
        Function worker;
        Pending idle;
        bool isOver,
            stands;
        TaskCall calls,
            last;

        /// <summary>The module that runs.</summary>
        public Instance Instance;

        // Hears of the task whose result the component does not want any more.
        internal Action<int> Cancelled;

        /// <summary>Whether a module needs this.</summary>
        public static bool Has(Module module)
        {
            return Array.IndexOf(module.ExportNames, "task loop") >= 0;
        }

        /// <summary>Adds the functions that the tasks need.</summary>
        public ComponentTasks(Imports imports)
        {
            imports.Add("component", "resume", "i:i", Resume);
            imports.Add("component", "suspend", ":", c => Stand(c, open[0]));
            imports.Add("component", "returned", "iii:", Returned);
            imports.Add("component", "idle", "i:", Idle);
            imports.Add("component", "cancelled", "i:", c =>
            {
                Cancelled?.Invoke(c.Int(0));
                return 0;
            });
        }

        long Resume(Call c)
        {
            int i = c.Int(0) - 1;
            if (i == -1)
            {
                worker = worker ?? Instance.Function("task stack");
                for (i = free; i < stacks.Length && stacks[i] != null; i++) { }
                c.Spend(100 + i - free);
                if (i == stacks.Length)
                    Array.Resize(ref stacks, i * 2);
                stacks[i] = new Stack { Run = worker.Begin(), Number = i + 1 };
                free = i + 1;
            }
            Stack one = (uint)i < (uint)stacks.Length ? stacks[i] : null;
            if (one == null || one.IsOpen)
                throw new WasmTrap(TrapKind.Trap, "no such stack, or it runs already");
            return Stand(c, one);
        }

        // The call that runs stands still, and Turn goes on with another one.
        long Stand(Call c, Stack next)
        {
            if (!IsRunning || next == open[0] && count == 1)
                throw new WasmTrap(TrapKind.Trap, "nobody goes on with this stack");
            open[count - 1].Stands = c.Wait();
            asks = next;
            return 0;
        }

        // Goes on for about so many steps with all stacks.
        void Turn(long steps)
        {
            if (count == 0)
                open[count++] = new Stack { Run = Instance.Function("task loop").Begin() };
            while (steps > 0)
            {
                Stack one = open[count - 1];
                long before = one.Run.Steps;
                one.Run.Run(steps);
                // To turn costs time too.
                steps -= one.Run.Steps - before + 50;
                Stack next = asks;
                asks = null;
                if (next != null && next != open[0])
                {
                    if (count == open.Length)
                        Array.Resize(ref open, count * 2);
                    open[count++] = next;
                    next.IsOpen = true;
                    next.Stands?.Done();
                    next.Stands = null;
                    continue;
                }
                int how =
                    next != null ? 0
                    : one.Run.IsDone ? 1
                    : 2;
                // Out of steps, or the scheduler waits for the game.
                if (count == 1 || how == 2 && !one.Run.IsWaiting)
                    return;
                if (how == 1)
                {
                    stacks[one.Number - 1] = null;
                    free = Math.Min(free, one.Number - 1);
                }
                one.IsOpen = false;
                open[--count] = null;
                open[count - 1].Stands.Done(one.Number * 4 + how);
            }
        }

        // After an error nothing runs again, and the store gets their memory back.
        void End()
        {
            open[0]?.Run.Stop();
            foreach (Stack one in stacks)
                one?.Run.Stop();
            stacks = open = new Stack[1];
        }

        /// <summary>Whether everything stands still until a function of the game gives its result.</summary>
        public bool IsIdle
        {
            get { return idle != null && stands; }
        }

        // Whether C# is in the middle of a call.
        internal bool IsRunning { get; private set; }

        long Returned(Call c)
        {
            TaskCall before = null;
            for (TaskCall one = calls; one != null; before = one, one = one.Next)
                if (one.Id == c.Int(0))
                {
                    if (before == null)
                        calls = one.Next;
                    else
                        before.Next = one.Next;
                    int at = c.Int(1);
                    if (one.Came != null)
                        one.Came(at);
                    else if (at != 0)
                        one.Result = (uint)Instance.Memory.ReadInt(at) | (long)Instance.Memory.ReadInt(at + 4) << 32;
                    one.IsDone = !one.IsLater;
                    last = one;
                    return 0;
                }
            throw new WasmTrap(TrapKind.Trap, "no such call");
        }

        long Idle(Call c)
        {
            if (c.Int(0) == 0 && calls != null)
                throw new WasmTrap(TrapKind.Trap, "deadlock detected: event loop cannot make further progress");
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

        /// <summary>Gives up all calls, such as those that take too long. The component stays in the middle of its work, and nothing can call it again: go on with a new instance.</summary>
        public void Stop()
        {
            if (IsRunning)
                throw new InvalidOperationException("the component is running");
            isOver = true;
            End();
        }

        internal void MustLive()
        {
            if (isOver && !IsRunning)
                throw new WasmTrap(
                    TrapKind.Trap,
                    "cannot enter component instance: an error stopped the components of this store"
                );
        }

        /// <summary>A call of a function by its name in the module, such as wasi:cli/run@0.3.0#run. Nothing runs before <see cref="TaskCall.Run"/>.</summary>
        /// <param name="registers">The arguments as the canonical ABI has them for a function without async: at most 16, or the place where all of them stand.</param>
        public TaskCall Begin(string name, params long[] registers)
        {
            TaskCall one = New(name);
            Start(one, registers, false);
            return one;
        }

        internal TaskCall New(string name)
        {
            MustLive();
            var words = Instance.Export(name) as Global;
            if (words == null)
                throw new WasmTrap(TrapKind.Unlinkable, "the component exports no function " + name);
            return calls = new TaskCall(this, (int)Instance.Function("task new").Call(words.Value)) { Next = calls };
        }

        // isHere: C# calls it in the middle of another call, so it runs now and to its end.
        internal void Start(TaskCall one, long[] registers, bool isHere)
        {
            int at = (int)Instance.Function("task room").Call(one.Id);
            for (int i = 0; i < registers.Length * 2; i++)
                Instance.Memory.WriteInt(at + i * 4, (int)(registers[i / 2] >> (i & 1) * 32));
            Instance.Function("task start").Call(one.Id, isHere ? 1 : 0);
        }

        /// <summary>Goes on for about so many steps with all calls, also with what one left behind that is done already.</summary>
        public void Run(long steps)
        {
            MustLive();
            isOver = IsRunning = true;
            Pending was = idle;
            idle = null;
            was?.Done();
            try
            {
                Turn(steps);
                isOver = false;
            }
            finally
            {
                IsRunning = false;
                if (isOver)
                    End();
            }
        }
    }

    /// <summary>A call of <see cref="ComponentTasks"/>.</summary>
    public sealed class TaskCall
    {
        readonly ComponentTasks tasks;
        internal readonly int Id;
        internal TaskCall Next;

        // Gets the place of the registers with the result, or 0 for a call that was cancelled. IsLater: the function calls something more after that.
        internal Action<int> Came;
        internal bool IsLater;

        /// <summary>Whether it came to its end.</summary>
        public bool IsDone { get; internal set; }

        /// <summary>The first register of the result, when it is done: for a function that gives a result without values 0 when it is good and 1 for an error.</summary>
        public long Result { get; internal set; }

        /// <summary>Whether it cannot go on before a function of the game gives its result. Then ask again in the next frame.</summary>
        public bool IsWaiting
        {
            get { return tasks.IsIdle; }
        }

        internal TaskCall(ComponentTasks tasks, int id)
        {
            this.tasks = tasks;
            Id = id;
        }

        /// <summary>As <see cref="ComponentTasks.Stop"/>, when it is not done.</summary>
        public void Stop()
        {
            if (!IsDone)
                tasks.Stop();
            IsDone = true;
        }

        /// <summary>Goes on for about so many steps, and says whether it is done.</summary>
        public bool Run(long steps)
        {
            if (!IsDone)
                tasks.Run(steps);
            return IsDone;
        }
    }
}
#endif
