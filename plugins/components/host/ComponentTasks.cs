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
        public ComponentTasks(Imports imports, Store store)
        {
            // This knows itself when C# may come in.
            store.AnyOrder = true;
            stacks = new Stacks(store);
            stacks.AddTo(imports);
            imports.Add("component", "new", ":i", c =>
                stacks.New(worker = worker ?? Instance.Function("task stack"), 0)
            );
            imports.Add("component", "returned", "iii:", Returned);
            imports.Add("component", "idle", "i:", Idle);
            imports.Add("component", "cancelled", "i:", c =>
            {
                Cancelled?.Invoke(c.Int(0));
                return 0;
            });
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
            if (IsRunning)
                throw new InvalidOperationException("the component is running");
            MustLive();
            isOver = IsRunning = true;
            Pending was = idle;
            idle = null;
            was?.Done();
            try
            {
                (loop = loop ?? Instance.Function("task loop").Begin()).Run(steps);
                isOver = false;
            }
            finally
            {
                IsRunning = false;
                // After an error nothing runs again, and the store gets their memory back.
                if (isOver)
                    stacks.Stop();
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
