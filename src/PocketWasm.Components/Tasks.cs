#if WASM_COMPONENTS
using System;
using System.Collections.Generic;

namespace PocketWasm
{
    // An instance of a component, as its functions see it.
    sealed class Inst
    {
        public readonly Tasks Tasks;

        // False while something runs for a value that crosses, such as the function that gives memory: then nothing may be called.
        public bool MayLeave = true;
#if !WASM_NO_ASYNC
        public int Backpressure,
            WaitingToEnter;

        // The one that runs, when functions of this kind may only run one after the other.
        public Thread Exclusive;
#endif
        public readonly Slots Handles,
            Threads;

        public Inst(Tasks tasks)
        {
            Tasks = tasks;
            Handles = new Slots(tasks.Store);
            Threads = new Slots(tasks.Store);
            tasks.Store.Charge(1000, "an instance of a component");
        }

        // The first thing that a function does which modules can call. It takes about as long as so many instructions.
        public void MustLeave()
        {
            Tasks.Store.Spend(50);
            if (!MayLeave)
                Fail.Trap("cannot leave component instance");
        }
    }

    // Things with numbers, from 1 on. A number that is free again is the next one that is given.
    sealed class Slots
    {
        object[] items = new object[4];
        int[] free = new int[4];
        int count = 1,
            freed;
        readonly Store store;
        public const int Most = (1 << 28) - 1;

        public Slots(Store store)
        {
            this.store = store;
        }

        public int Add(object one)
        {
            int i = freed > 0 ? free[--freed] : count;
            if (i == count)
            {
                if (i == items.Length)
                {
                    if (i > Most)
                        Fail.Trap("too many handles");
                    // The list and what is in it.
                    store.Room(i * 100L, "handles");
                    // The one whose length says when, last.
                    Array.Resize(ref free, i * 2);
                    Array.Resize(ref items, i * 2);
                    store.Charge(i * 100L);
                }
                count++;
            }
            items[i] = one;
            return i;
        }

        public object Get(int i)
        {
            if ((uint)i >= (uint)count || items[i] == null)
                Fail.Trap("unknown handle index " + (uint)i);
            return items[i];
        }

        public object Remove(int i)
        {
            object one = Get(i);
            items[i] = null;
            free[freed++] = i;
            return one;
        }

        public static void Wrong(int i)
        {
            Fail.Trap("handle index " + (uint)i + " used with the wrong type");
        }
    }

    // Code of a component that can stop and go on, on its own stack. It needs no thread of the system: when it stops, its part of the store's stack is put aside.
    sealed class Thread
    {
        public readonly Task Task;
        public readonly Inst Inst;

        // The number in its instance.
        public int Index;

        // What it does when it gets control, before its code goes on.
        public Action Then;

        // The code that runs or is paused, what waits for its results, and the nested run of the scheduler that it belongs to.
        public Execution Run;
        public Action<long[]> Returned;
        public int Level;

        // The result that the code waits for. Null when it cannot pause, then Given has it.
        public Pending Pending;
        public long[] Given;

        // Says whether it can go on. Null: it runs, or waits until another one says so.
        public Func<bool> Ready;

        // Whether it waits for something outside of all components, or for a synchronous call whose end depends on others.
        public bool IsOutside,
            IsCalling;

        // Who gets control when this one stops.
        public Thread Resumer;
#if !WASM_NO_ASYNC
        public bool CanCancel,
            IsSuspended;
        public long Storage;
#endif

        public Thread(Task task, Inst inst)
        {
            Task = task;
            Inst = inst;
        }

        public bool IsReady
        {
            get { return Ready != null && Ready(); }
        }

        // The results that its code waits for.
        public void Give(params long[] results)
        {
            Pending p = Pending;
            Pending = null;
            if (p != null)
                p.Done(results);
            else
                Given = results;
        }
    }

    // All threads of the components of a store. One has control, the others wait. Nothing here calls itself, however deep components call each other.
    sealed class Tasks
    {
        public readonly Store Store;
        public Thread Current;
        readonly List<Thread> waiting = new List<Thread>();

        // How many of them were looked at. Each is a step for the one who looks.
        long looked;

#if !WASM_NO_ASYNC
        // How many ends of streams and futures the game has. A component may wait for one of them.
        public int Open;

        // The calls that a component gave up. The game has their arguments until it answers, or knows that nobody wants the result.
        readonly List<HostCall> givenUp = new List<HostCall>();

        public void GiveUp(HostCall one)
        {
            one.WasGivenUp = true;
            givenUp.Add(one);
            // What is left of such a call: the object and the arguments.
            one.Held -= 800;
            Store.Charge(-800);
        }

        // What counted for those that the game is through with.
        void GiveBack()
        {
            // A component chose how many there are, and each loop looks at all of them.
            looked += givenUp.Count;
            for (int i = givenUp.Count - 1; i >= 0; i--)
            {
                HostCall one = givenUp[i];
                if (!one.IsDone && !one.IsHeard)
                    continue;
                Store.Charge(-one.Held);
                givenUp[i] = givenUp[givenUp.Count - 1];
                givenUp.RemoveAt(givenUp.Count - 1);
            }
        }
#endif

        // Those that components name and the game does not.
        public readonly Bag Resources = new Bag();

        // After an error of a component nothing in the store runs any more: nobody knows in which state it stopped.
        public bool IsDead;

        // How many components are being started, one by the other.
        public int Deep;
        int level;

        // Whether the call goes on in pieces. Then C# in it that calls a component has more steps than the piece, as in the core.
        bool isSliced;

        public Tasks(Store store)
        {
            Store = store;
#if !WASM_NO_ASYNC
            // Each task has a stack of its own, and one lets others in only where the Component Model says so.
            store.AnyOrder = true;
#endif
        }

        public static Tasks Of(Store store)
        {
            return store.Tasks = store.Tasks ?? new Tasks(store);
        }

        public void MustLive()
        {
            if (IsDead)
                Fail.Trap("cannot enter component instance: an error stopped the components of this store");
        }

        // Before anything is touched, for this is a mistake of the game and no end of the component.
        public void MustNotRun()
        {
            if (InGame || Store.IsBusy)
                throw new InvalidOperationException("the component is running");
        }

        // Gives up what stands in the list and did not begin yet.
        public void Forget(Thread one)
        {
            looked += waiting.Count;
            waiting.Remove(one);
            Store.Charge(-ThreadBytes);
        }

        // For code that runs while an instance is made.
        public Inst Enter(Inst inst)
        {
            Current = new Thread(null, inst);
            return inst;
        }

        public void Leave(Inst inst)
        {
            Current = new Thread(null, inst);
        }

        // ---- what the thread that has control can do. Each is the last thing in its step.

        // Waits until ready says yes, or without it until another thread wants it.
        public void Block(Func<bool> ready, Action then, bool outside = false)
        {
            Thread me = Current;
            me.Then = then;
            Wait(me, ready, outside);
            Current = me.Resumer;
            me.Resumer = null;
        }

        // Lets another one run, and goes on when that one stops.
        public void Resume(Thread other, Action then)
        {
            Current.Then = then;
            other.Resumer = Current;
            Wake(other);
            Current = other;
        }

#if !WASM_NO_ASYNC
        // Lets another one run in its place.
        public void Switch(Thread other, Func<bool> ready, Action then)
        {
            Thread me = Current;
            Block(ready, then);
            other.Resumer = Current;
            Wake(other);
            Current = other;
        }
#endif

        void Wait(Thread one, Func<bool> ready, bool outside)
        {
            one.Ready = ready;
            one.IsOutside = outside;
            one.IsCalling = false;
#if !WASM_NO_ASYNC
            one.IsSuspended = ready == null;
#endif
            if (ready != null)
                waiting.Add(one);
        }

        // One that was told to go on later.
        public void Later(Thread one, Func<bool> ready = null)
        {
            Wait(one, ready ?? Fixed.Always, ready != null);
        }

        void Wake(Thread one)
        {
            if (one.Ready != null)
            {
                looked += waiting.Count;
                waiting.Remove(one);
            }
            one.Ready = null;
#if !WASM_NO_ASYNC
            one.IsSuspended = false;
#endif
        }

        // Runs a function of a module in the thread that has control.
        public void Run(Function f, long[] arguments, Action<long[]> then)
        {
            Current.Run = f.Begin(arguments);
            Current.Returned = then;
            Current.Level = level;
        }

        public void End()
        {
            Thread me = Current;
            Current = me.Resumer;
            me.Resumer = null;
            Store.Charge(-ThreadBytes);
        }

        const long ThreadBytes = 600;

        public Thread New(Task task, Inst inst)
        {
            Store.Charge(ThreadBytes, "tasks");
            return new Thread(task, inst);
        }

        // For a function of C# that a module called, and that has to give control away: start does so. When the module cannot stop, because C# stands between it and here, the others run inside of this call.
        public long Pause(Call c, Action start)
        {
            Thread me = Current;
            bool pauses = Store.MayPause;
            me.Pending = pauses ? c.Later() : null;
            start();
            if (pauses)
                return 0;
            Inside(() => Current == me && me.Then == null);
            return me.Given.Length > 0 ? me.Given[0] : 0;
        }

        // ---- calls between components

        // The thread that has control calls f. gives: its arguments, when it wants them; takes: its result, or Fixed.Cancelled. then: when it is done, or waits; one that is not async has its result then.
        public void Call(
            ComponentFunction f,
            Func<object[]> gives,
            Action<object> takes,
            Action<Task> then,
            bool isForHost = false
        )
        {
            var task = new Task(f, gives, takes) { IsForHost = isForHost };
            Thread one = New(task, f.Inst);
            task.Implicit = one;
            one.Then = task.Enter;
            Resume(one, () => Settle(task, then));
        }

        void Settle(Task task, Action<Task> then)
        {
#if WASM_NO_ASYNC
            if (task.IsResolved)
#else
            if (task.F.Type.IsAsync || task.IsResolved)
#endif
            {
                then(task);
                return;
            }
            // C# waits for it and no component does, so all others may go on: a plugin for WASI 0.3 is one of them.
            if (task.IsForHost)
            {
                Block(() => task.IsResolved, () => then(task));
                return;
            }
            // The others of its instance may help it to its end.
            Thread next = Helper(task, true);
            if (next != null)
                Resume(next, () => Settle(task, then));
            // A function of C# that takes its time holds up only the time: the component cannot see it. Whoever can help meanwhile is asked by Pick itself. Were it asked here too, one that waits like this would ask all others that do, those ask it again, and nobody counts that.
            else if (Helper(task, false) != null)
            {
                Thread me = Current;
                Block(() => task.IsResolved, () => then(task));
                me.IsCalling = true;
            }
            else
                Fail.Trap("cannot block a synchronous task before returning");
        }

        // A thread of the task's instance that can go on, or one that waits for a function of C#, itself or through another call.
        Thread Helper(Task task, bool isReady)
        {
            looked += waiting.Count;
            for (int i = 0; i < waiting.Count; i++)
            {
                Thread one = waiting[i];
                if (
                    one.Inst == task.F.Inst
                    && one.Index > 0
                    && (one.Run == null || one.Level == level)
                    && (isReady ? one.Ready() : one.IsOutside || one.IsCalling)
                )
                    return one;
            }
            return null;
        }

        // Whether two types look the same. A component can write one down twice and ask often, so it pays for the way through both.
        public bool Same(CType a, CType b)
        {
            if (a != null && a != b)
                Store.Spend(a.Weight);
            return CType.Same(a, b, null);
        }

        // Lets go of a resource: its component hears of it, or C#.
        public void Drop(Resource type, object rep, Action then)
        {
            if (type.Dropped != null)
            {
                InGame = true;
                type.Dropped(rep);
                InGame = false;
                then();
            }
            else if (type.Drop == null)
                then();
            else
                Call(
                    new ComponentFunction
                    {
                        Type = Fixed.Drops,
                        Callee = type.Drop,
                        Options = Fixed.Options,
                        Inst = type.Home,
                    },
                    () => new[] { (object)(uint)(int)rep },
                    Fixed.Nothing,
                    task => then()
                );
        }

        // Functions of C# for modules look for their memory at the instance that calls. Here this is one with nothing but the memory.
        public Instance Around(Memory memory)
        {
            if (memory == null || lastAround != null && lastAround.Main == memory)
                return memory == null ? null : lastAround;
            byte wide = 0;
#if !WASM_NO_MEMORIES
            if (memory.Wide)
                wide = 4;
#endif
            var module = new Module(
                new byte[] { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0, 2, 8, 1, 1, 0x6D, 1, 0x6D, 2, wide, 0 }
            );
            return lastAround = new Instance(module, new Imports().Add("m", "m", memory), Store);
        }

        Instance lastAround;

        // Whether code of the game runs, whose errors pass as they are.
        public bool InGame;

#if !WASM_NO_ASYNC
        // Asks a task to end early.
        public void Cancel(Task task, Action then)
        {
            bool begins = task.State == TaskState.Initial;
            task.State = TaskState.PendingCancel;
            if (begins || task.Implicit.CanCancel && task.Implicit.IsReady)
                Resume(task.Implicit, then);
            else
                then();
        }
#endif

        // ---- the loop

        // Goes on until done says so. False when the steps are used up, or when everything waits for something outside.
        public bool Loop(Func<bool> done, ref long steps, bool sliced)
        {
#if !WASM_NO_ASYNC
            GiveBack();
#endif
            long reserve = sliced ? Store.MaxSteps : 0;
            isSliced = sliced;
            steps = Math.Min(steps, Store.MaxSteps);
            // What catches and throws again keeps the stack of each turn between C# and components until the last one is through. So an error is caught where it becomes another one, and nowhere else.
            bool ended = false;
            // The first of a thread takes nothing of the limit. One in the C# function of a component in another store takes a turn, as Inside does for one in the same store.
            var turn = level == 0 ? Store.TakeTurn(Turn) : default;
            try
            {
                // Before the first round, which there may not be: what was looked at since the last loop costs steps as well.
                steps -= looked;
                looked = 0;
                if (steps < 0 && !sliced)
                    Fail.Limit(Fail.NoFuel);
                while (!done())
                {
                    if (Current == null)
                    {
                        Current = Pick(out bool outside);
                        if (Current == null)
                        {
#if !WASM_NO_ASYNC
                            outside |= Open > 0;
#endif
                            if (outside)
                            {
                                ended = true;
                                return false;
                            }
                            Fail.Trap("deadlock detected: event loop cannot make further progress");
                        }
                        Wake(Current);
                    }
                    steps -= looked;
                    looked = 0;
                    if (steps <= 0)
                    {
                        if (sliced)
                        {
                            ended = true;
                            return false;
                        }
                        Fail.Limit(Fail.NoFuel);
                    }
                    Step(ref steps, reserve);
                }
                return ended = true;
            }
            // An exception of a module ends at the edge of its component.
            catch (WasmTrap e) when (e.Kind == TrapKind.Exception)
            {
                var trap = new WasmTrap(TrapKind.Trap, e.Message, e);
#if !WASM_NO_TRACES
                trap.Way = e.Way;
#endif
                throw trap;
            }
            catch (Exception e) when (!InGame && !(e is WasmTrap))
            {
                // .NET says so of an array that no component can have, such as one of dates.
                throw e is ArgumentException ? new WasmTrap(TrapKind.Trap, e.Message, e) : Store.Converted(e);
            }
            finally
            {
                turn.Dispose();
                if (!ended)
                    Stop();
            }
        }

        // Whether anything is left that can run now.
        public bool IsIdle
        {
            get { return Current == null && Pick(out _) == null; }
        }

        public void Stop()
        {
            IsDead = true;
            // After an error: what is paused is gone.
            Store.Abandon(Current);
            foreach (Thread one in waiting)
                Store.Abandon(one);
            Current = null;
            waiting.Clear();
        }

        Thread Pick(out bool outside)
        {
            outside = false;
            looked += waiting.Count;
            for (int i = 0; i < waiting.Count; i++)
            {
                Thread one = waiting[i];
                // Code that was paused outside of the call where this runs cannot go on in it.
                if (one.Run != null && one.Level != level)
                {
                    outside |= one.IsOutside;
                    continue;
                }
                if (one.Ready())
                    return one;
                outside |= one.IsOutside;
            }
            return null;
        }

        void Step(ref long steps, long reserve)
        {
            Thread me = Current;
            if (me.Then != null)
            {
                Action then = me.Then;
                me.Then = null;
                Store.Refill(steps + reserve);
                then();
                if (Store.Fuel < 0)
                    Fail.Limit(Fail.NoFuel);
                steps = Math.Max(0, Store.Fuel - reserve) - 100;
                return;
            }
            if (me.Run == null)
            {
                End();
                return;
            }
            bool done = Store.Go(me.Run, steps);
            steps = Math.Min(steps, Store.Fuel) - 1;
            if (done)
            {
                Execution run = me.Run;
                me.Run = null;
                me.Then = () => me.Returned(run.Results);
            }
            // A function of C# for modules said that its result comes later.
            else if (me.Run.IsWaiting && Current == me && me.Then == null)
                Block(() => !me.Run.IsWaiting, null, true);
        }

        // What a turn from C# into a component and back takes of the thread's stack, in the 512 bytes that Limits.Nesting counts: 1.7 KB as IL2CPP code, 1 KB on .NET, 3.2 KB on Mono. The core counts one more itself.
        const int Turn = 3;

        // The same inside of a function of C# that a module called.
        public void Inside(Func<bool> done)
        {
            var turn = Store.TakeTurn(Turn);
            var was = Store.EnterInside(isSliced, out long steps);
            level++;
            bool wasSliced = isSliced;
            try
            {
                if (!Loop(done, ref steps, false))
                    Fail.Trap("cannot block a synchronous task before returning: it waits for a function of C#");
            }
            finally
            {
                level--;
                turn.Dispose();
                isSliced = wasSliced;
                Store.LeaveInside(was, steps);
            }
        }
    }

    enum TaskState
    {
        Initial,
        Started,
        PendingCancel,
        CancelDelivered,
        Resolved,
    }

    // A call of a function that a component gives.
    sealed class Task
    {
        public readonly ComponentFunction F;
        readonly Func<object[]> gives;
        readonly Action<object> takes;
        public TaskState State;

        // Whether C# calls.
        public bool IsForHost;

        // How many handles it was lent and has not given back.
        public int Borrows;

        // What C# lent it.
        public Loan Lent;
        public Thread Implicit;

        public Task(ComponentFunction f, Func<object[]> gives, Action<object> takes)
        {
            F = f;
            this.gives = gives;
            this.takes = takes;
        }

        public bool IsResolved
        {
            get { return State == TaskState.Resolved; }
        }

        Tasks Tasks
        {
            get { return F.Inst.Tasks; }
        }
#if !WASM_NO_ASYNC
        bool IsAlone
        {
            get { return F.Type.IsAsync && (!F.Options.IsAsync || F.Options.Callback != null); }
        }
        bool HasBackpressure
        {
            get { return F.Inst.Backpressure > 0 || IsAlone && F.Inst.Exclusive != null; }
        }
#endif

        public void Enter()
        {
#if !WASM_NO_ASYNC
            Inst inst = F.Inst;
            if (!F.Type.IsAsync || !HasBackpressure && inst.WaitingToEnter == 0)
            {
                Begin();
                return;
            }
            inst.WaitingToEnter++;
            Tasks.Block(
                () => !HasBackpressure,
                () =>
                {
                    inst.WaitingToEnter--;
                    if (IsCancelled())
                    {
                        Cancel();
                        Tasks.End();
                    }
                    else
                        Begin();
                }
            );
#else
            Begin();
#endif
        }

        void Begin()
        {
#if !WASM_NO_ASYNC
            if (IsAlone)
                F.Inst.Exclusive = Implicit;
#endif
            Implicit.Index = F.Inst.Threads.Add(Implicit);
            State = TaskState.Started;
            long[] flat = new Abi(F.Options, F.Inst) { Task = this, IsForHost = IsForHost }.Lower(
                F.Type.Of,
                gives(),
                CType.MostFlat
            );
#if !WASM_NO_ASYNC
            if (F.Options.IsAsync)
            {
                Tasks.Run(F.Callee, flat, r =>
                {
                    if (F.Options.Callback == null)
                        Leave();
                    else
                        Next((int)r[0]);
                });
                return;
            }
#endif
            Tasks.Run(F.Callee, flat, Done);
        }

        void Done(long[] flat)
        {
            CType result = F.Type.Result;
            Return(
                result == null
                    ? null
                    : new Abi(F.Options, F.Inst) { Task = this, IsForHost = IsForHost }.Lift(new[] { result }, flat, 1)[
                        0
                    ]
            );
            if (F.Options.PostReturn != null)
            {
                F.Inst.MayLeave = false;
                F.Inst.Tasks.Store.CallInside(F.Options.PostReturn, flat);
                F.Inst.MayLeave = true;
            }
            Leave();
        }

        void Leave()
        {
            F.Inst.Threads.Remove(Implicit.Index);
#if !WASM_NO_ASYNC
            if (IsAlone)
                F.Inst.Exclusive = null;
#endif
            Tasks.End();
        }

#if !WASM_NO_ASYNC
        // What the function or its callback said: done, let others run, or wait for a set.
        void Next(int packed)
        {
            int code = packed & 15;
            Inst inst = F.Inst;
            if (code == 0)
            {
                Leave();
                return;
            }
            if (code > 2)
                Fail.Trap("unsupported callback code: " + code);
            if (IsCancelled())
            {
                Callback(6, 0, 0);
                return;
            }
            WaitableSet set = null;
            if (code == 2)
                set = WaitableSet.At(inst, (int)((uint)packed >> 4));
            inst.Exclusive = null;
            Implicit.CanCancel = true;
            if (set != null)
                set.Waiting++;
            Tasks.Block(
                () => inst.Exclusive == null && (set == null || set.IsReady || State == TaskState.PendingCancel),
                () =>
                {
                    if (set != null)
                        set.Waiting--;
                    Implicit.CanCancel = false;
                    inst.Exclusive = Implicit;
                    if (IsCancelled())
                        Callback(6, 0, 0);
                    else if (set == null)
                        Callback(0, 0, 0);
                    else
                    {
                        Waitable one = set.First;
                        int payload = one.TakeEvent();
                        Callback(one.Code, one.Index, payload);
                    }
                }
            );
        }

        void Callback(int code, int index, int payload)
        {
            Tasks.Run(F.Options.Callback, new long[] { code, index, payload }, r => Next((int)r[0]));
        }

        // Whether it was asked to end. It hears that once.
        public bool IsCancelled()
        {
            if (State != TaskState.PendingCancel)
                return false;
            State = TaskState.CancelDelivered;
            return true;
        }
#endif

        public void Return(object result)
        {
#if !WASM_NO_ASYNC
            if (IsResolved)
                Fail.Trap("`task.return` or `task.cancel` called more than once for current task");
#endif
            if (Borrows > 0)
                Fail.Trap("borrow handles still remain at the end of the call");
            State = TaskState.Resolved;
            Loan.End(ref Lent, Tasks.Store);
            takes(result);
        }

#if !WASM_NO_ASYNC
        public void Cancel()
        {
            if (State != TaskState.CancelDelivered)
                Fail.Trap("`task.cancel` called by task which has not been cancelled");
            if (Borrows > 0)
                Fail.Trap("borrow handles still remain at the end of the call");
            State = TaskState.Resolved;
            Loan.End(ref Lent, Tasks.Store);
            takes(Fixed.Cancelled);
        }
#endif
    }

    // A function that a component gives, or one of C#.
    sealed class ComponentFunction
    {
        public CType Type;
        public Function Callee;
        public Options Options;
        public Inst Inst;

        // One of C#: with values, or as modules see it.
        public Func<HostCall, object> Host;
        public Function Raw;
    }

    // How values cross for a function: the options of a file.
    sealed class Options
    {
        public Memory Memory;
        public Function Realloc,
            PostReturn,
            Callback;

        // 0: UTF-8, 1: UTF-16, 2: Latin-1 or UTF-16.
        public int Encoding;
        public bool IsAsync,
            HasMemory;

        // While a component is checked: which options were there.
        public Item MemoryType,
            ReallocType,
            PostReturnType,
            CallbackType;

#if !WASM_NO_MEMORIES
        public bool IsWide
        {
            get { return Memory != null ? Memory.Wide : MemoryType != null && MemoryType.Wide; }
        }
#else
        public bool IsWide
        {
            get { return false; }
        }
#endif
    }

    // What the store needs for this. It pauses a call where it stands on its stack, so only the newest can go on. Here others go on too: what is above is put aside and comes back later, at the same place.
    partial class Store
    {
        internal Tasks Tasks;

        internal bool MayPause
        {
            get { return CanStop; }
        }

        // Counts more for what stands on the thread now, and what is above it, until Dispose.
        internal readonly struct TurnTaken : IDisposable
        {
            readonly OnThread thread;
            readonly int more;

            public TurnTaken(OnThread thread, int more)
            {
                this.thread = thread;
                this.more = more;
            }

            public void Dispose()
            {
                if (thread != null)
                    thread.Level -= more;
            }
        }

        internal TurnTaken TakeTurn(int more)
        {
            OnThread thread = here;
            if (thread == null || thread.Level == 0)
                return default;
            if (thread.Level + more > Math.Min(thread.Most, limits.Nesting))
                Fail.Limit("C# and components call each other too deep");
            thread.Level += more;
            return new TurnTaken(thread, more);
        }

        // A function of C# for modules in the place of one of a component, with the memory that this one names. It is called first of all, so its registers are the last ones.
        internal long CallRaw(Function f, Instance caller)
        {
            return f.Host(new Call(this, caller, f.Type, top - Math.Max(f.Type.Params.Length, f.Type.Results.Length)));
        }

        internal void Abandon(Thread one)
        {
            Execution x = one == null ? null : one.Run;
            if (x != null && !x.IsDone && !x.Runs && (nesting == 0 || x.At < 0 || x.Apart >= 0))
                Stop(x);
        }

        // What stands inside of a call for the core, and so has only the fuel that is there. Gives how it was.
        int EnterCall()
        {
            int was = nesting;
            if (was == 0)
            {
                nesting = 1;
#if WASM_COMPILED
                room = Room();
#endif
            }
            return was;
        }

        // A call that cannot stop.
        internal long CallInside(Function f, params long[] arguments)
        {
            int was = EnterCall();
            try
            {
                return Call(f, arguments, null);
            }
            finally
            {
                nesting = was;
            }
        }

        // An instance of a module of a component. All of them share the steps of one call.
        internal Instance Start(Module module, Imports imports)
        {
            int was = EnterCall();
            try
            {
                return new Instance(module, imports, this);
            }
            finally
            {
                nesting = was;
            }
        }

        internal sealed class Stand
        {
            public int Nesting;
            public bool InHost;
            public Execution Running;
            public long Reserve,
                Slice,
                All;
        }

        internal void Refill(long steps)
        {
            Fuel = steps;
            reserve = 0;
        }

        internal Stand EnterInside(bool sliced, out long steps)
        {
            steps = sliced ? Math.Min(Fuel + reserve, MostFuel) : Fuel;
            var was = new Stand
            {
                Slice = Fuel,
                All = steps,
                Nesting = nesting,
                InHost = inHost,
                Running = running,
                Reserve = reserve,
            };
            nesting = 0;
            inHost = false;
            running = null;
            return was;
        }

        internal void LeaveInside(Stand was, long steps)
        {
            MakeRoom(null);
            nesting = was.Nesting;
            inHost = was.InHost;
            running = was.Running;
            Fuel = steps;
            if (was.All == was.Slice)
                reserve = was.Reserve;
            else
                Keep(was.Slice, was.All);
        }
    }
}
#endif
