#if WASM_COMPONENTS
using System;

namespace WasmCore
{
    // Functions between a component and its modules: those that cross its border, and those that the standard gives.
    partial class Scope
    {
        Thing Canon()
        {
            int what = r.Byte();
            if (what < 2)
            {
                Zero(r.Byte());
                int f = r.U();
                Options o = ReadOptions();
                return what == 1
                    ? Lowered(At(Sort.Func, f), o)
                    : Lifted(At(Sort.CoreFunc, f), o, Expect(At(Sort.Type, r.U()), Kind.Func));
            }
            var one = new Builtin { What = what, Inst = inst };
            string signature = "i:i";
            switch (what)
            {
                case 2:
                case 4:
                    one.Resource = Mine();
                    break;
                case 3:
                    one.Resource = Expect(At(Sort.Type, r.U()), Kind.Resource).Resource;
                    signature = "i:";
                    break;
                case 0x24:
                case 0x25:
                case 5:
                    signature = ":";
                    break;
                case 9:
                    signature = TaskReturn(one);
                    break;
                case 0x0A:
                    Context();
                    signature = ":i";
                    break;
                case 0x0B:
                    Context();
                    signature = "i:";
                    break;
                case 6:
                    one.IsAsync = Async();
                    break;
                case 0x0D:
                case 0x1E:
                case 0x22:
                case 0x28:
                    signature = "i:";
                    break;
                case 0x0E:
                case 0x15:
                    OfStream(one, what == 0x15);
                    signature = ":l";
                    break;
                case 0x0F:
                case 0x10:
                case 0x16:
                case 0x17:
                    OfStream(one, what >= 0x16);
                    one.IsReader = what == 0x0F || what == 0x16;
                    one.Options = ReadOptions();
                    one.IsAsync = one.Options.IsAsync;
                    if (one.Type.Of.Length > 0)
                        Need(one.Options, one.IsReader && one.Type.Of[0].HasPlace);
                    if (one.Options.PostReturnType != null || one.Options.CallbackType != null)
                        Fail.Invalid("canonical option `post-return` or `callback` cannot be specified here");
                    signature =
                        what >= 0x16
                            ? one.Options.IsWide
                                ? "il:i"
                                : "ii:i"
                            : one.Options.IsWide
                                ? "ill:i"
                                : "iii:i";
                    break;
                case 0x11:
                case 0x12:
                case 0x18:
                case 0x19:
                    OfStream(one, what >= 0x18);
                    one.IsReader = what == 0x11 || what == 0x18;
                    one.IsAsync = Async();
                    break;
                case 0x13:
                case 0x14:
                case 0x1A:
                case 0x1B:
                    OfStream(one, what >= 0x1A);
                    one.IsReader = what == 0x13 || what == 0x1A;
                    signature = "i:";
                    break;
                case 0x2E:
                case 0x2F:
                    OfStream(one, what == 0x2F);
                    signature = "ii:";
                    break;
                case 0x1C:
                    one.Options = ReadOptions();
                    Need(one.Options, false);
                    signature = one.Options.IsWide ? "ll:i" : "ii:i";
                    break;
                case 0x1D:
                    one.Options = ReadOptions();
                    Need(one.Options, true);
                    signature = one.Options.IsWide ? "il:" : "ii:";
                    break;
                case 0x20:
                case 0x21:
                    Zero(r.Byte());
                    one.Options = OfMemory(r.U());
                    signature = one.Options.IsWide ? "il:i" : "ii:i";
                    break;
                case 0x23:
                    signature = "ii:";
                    break;
                case 0x0C:
                case 0x29:
                    Zero(r.Byte());
                    signature = ":i";
                    break;
                case 0x1F:
                case 0x26:
                    signature = ":i";
                    break;
                case 0x27:
                    NewThread(one);
                    signature = "ii:i";
                    break;
                case 0x2A:
                case 0x2B:
                case 0x2C:
                case 0x2D:
                    Zero(r.Byte());
                    break;
                default:
                    Fail.Malformed("invalid leading byte for canonical function");
                    break;
            }
            return Core(signature, one);
        }

        // A function that modules of the component can import.
        Thing Core(string signature, Builtin one)
        {
            one.Count = signature.IndexOf(':');
            FuncType type = Letters.Parse(signature);
            Store store = inst?.Tasks.Store;
            return new Thing
            {
                Sort = Sort.CoreFunc,
                Core = new Item { Function = type },
                Real = IsReal ? new Function(store, store.Intern(type), null, one.Run) : null,
            };
        }

        // ---- what stands behind the number of a function in the file

        bool Async()
        {
            int b = r.Byte();
            if (b > 1)
                Zero(b);
            return b == 1;
        }

        void Context()
        {
            int type = r.Byte();
            if (type == 0x7E)
                Fail.Invalid("context of the type i64 is not known here");
            if (type != 0x7F)
                Fail.Malformed("invalid leading byte for the type of a context");
            if (r.U() != 0)
                Fail.Invalid("immediate must be zero: there is one context");
        }

        Resource Mine()
        {
            Resource one = Expect(At(Sort.Type, r.U()), Kind.Resource).Resource;
            if (one.Definer != this)
                Fail.Invalid("the type index is not a local resource");
            return one;
        }

        void OfStream(Builtin one, bool isFuture)
        {
            one.Type = At(Sort.Type, r.U()).Type;
            if (one.Type.Kind != (isFuture ? Kind.Future : Kind.Stream))
                Fail.Invalid(isFuture ? "`future` requires a future type" : "`stream` requires a stream type");
        }

        Options OfMemory(int i)
        {
            Thing one = At(Sort.Memory, i);
            return new Options { Memory = (Memory)one.Real, MemoryType = one.Core };
        }

        Options ReadOptions()
        {
            var o = new Options();
            int seen = 0;
            for (int i = r.Count(); i > 0; i--)
            {
                int what = r.Byte();
                if (what > 7)
                    Fail.Malformed("invalid leading byte for canonical option");
                int bit = what < 3 ? 1 : 1 << what;
                if ((seen & bit) != 0)
                    Fail.Invalid(
                        "canonical option is specified more than once, or canonical encoding option conflicts with another one"
                    );
                seen |= bit;
                if (what < 3)
                    o.Encoding = what;
                else if (what == 6)
                    o.IsAsync = true;
                else if (what == 3)
                {
                    Thing one = At(Sort.Memory, r.U());
                    o.Memory = (Memory)one.Real;
                    o.MemoryType = one.Core;
                    o.HasMemory = true;
                }
                else
                {
                    Thing one = At(Sort.CoreFunc, r.U());
                    var f = (Function)one.Real;
                    Item type = one.Core ?? none;
                    if (what == 4)
                    {
                        o.Realloc = f;
                        o.ReallocType = type;
                    }
                    else if (what == 5)
                    {
                        o.PostReturn = f;
                        o.PostReturnType = type;
                    }
                    else
                    {
                        o.Callback = f;
                        o.CallbackType = type;
                    }
                }
            }
            if (o.ReallocType != null)
            {
                if (!o.HasMemory)
                    Fail.Invalid("canonical option `realloc` requires `memory` to also be specified");
                if (!IsReal && Letters.Show(o.ReallocType.Function) != (o.IsWide ? "llll:l" : "iiii:i"))
                    Fail.Invalid("canonical option `realloc` uses a core function with an incorrect signature");
            }
            if (o.PostReturnType != null && o.IsAsync)
                Fail.Invalid("canonical option `post-return` cannot be specified together with `async`");
            if (o.CallbackType != null)
            {
                if (!o.IsAsync)
                    Fail.Invalid("canonical option `callback` requires `async`");
                if (!IsReal && Letters.Show(o.CallbackType.Function) != "iii:i")
                    Fail.Invalid("canonical option `callback` uses a core function with an incorrect signature");
            }
            return o;
        }

        static readonly Item none = new Item();

        static void Need(Options o, bool realloc)
        {
            if (!o.HasMemory)
                Fail.Invalid("canonical option `memory` is required");
            if (realloc && o.ReallocType == null)
                Fail.Invalid("canonical option `realloc` is required");
        }

        internal static bool AnyPlace(CType[] types)
        {
            foreach (CType one in types)
                if (one.HasPlace)
                    return true;
            return false;
        }

        static int Count(CType[] types)
        {
            int n = 0;
            foreach (CType one in types)
                if (n <= CType.MostFlat)
                    n += one.Flat(false).Length;
            return n;
        }

        // ---- across the border

        Thing Lifted(Thing callee, Options o, CType type)
        {
            if (o.IsAsync && !type.IsAsync)
                Fail.Invalid("the `async` canonical option requires an async function type");
            bool async = o.IsAsync;
            if (AnyPlace(type.Of) || Count(type.Of) > CType.MostFlat)
                Need(o, true);
            if (
                type.Result != null
                && (type.Result.HasPlace || type.Result.Flat(false).Length > (async ? CType.MostFlat : 1))
            )
                Need(o, false);
            if (!IsReal)
            {
                string signature = type.Flatten(false, async, o.CallbackType != null, o.IsWide),
                    its = Letters.Show(callee.Core.Function);
                if (its != signature)
                    Fail.Invalid(
                        "lowered parameter or result types `"
                            + signature
                            + "` do not match those of the function `"
                            + its
                            + "`"
                    );
                if (
                    o.PostReturnType != null
                    && Letters.Show(o.PostReturnType.Function) != its.Substring(its.IndexOf(':') + 1) + ":"
                )
                    Fail.Invalid("canonical option `post-return` uses a core function with an incorrect signature");
            }
            return new Thing
            {
                Sort = Sort.Func,
                Type = type,
                Real = IsReal
                    ? new ComponentFunction
                    {
                        Type = type,
                        Callee = (Function)callee.Real,
                        Options = o,
                        Inst = inst,
                    }
                    : null,
            };
        }

        Thing Lowered(Thing callee, Options o)
        {
            CType type = callee.Type;
            bool async = o.IsAsync;
            if (async && !type.IsAsync)
                Fail.Invalid("the `async` canonical option requires an async function type");
            if (o.PostReturnType != null)
                Fail.Invalid("canonical option `post-return` cannot be specified for lowerings");
            if (o.CallbackType != null)
                Fail.Invalid("canonical option `callback` cannot be specified for lowerings");
            if (AnyPlace(type.Of) || Count(type.Of) > (async ? 4 : CType.MostFlat))
                Need(o, false);
            if (type.Result != null && (type.Result.HasPlace || type.Result.Flat(false).Length > (async ? 0 : 1)))
                Need(o, type.Result.HasPlace);
            var f = callee.Real as ComponentFunction;
            string signature = type.Flatten(true, async, false, o.IsWide);
            if (IsReal && f == null)
                Fail.Unlinkable("nothing gives a function");
            var one = new Builtin
            {
                What = 1,
                Inst = inst,
                Type = type,
                Options = o,
                IsAsync = async,
                Callee = f,
            };
            if (IsReal && f.Raw != null && !async)
            {
                one.What = 0;
                one.Around = inst.Tasks.Around(o.Memory);
            }
            return Core(signature, one);
        }

        string TaskReturn(Builtin one)
        {
            int results = r.Byte();
            if (results > 1)
                Fail.Malformed("invalid leading byte for component function results");
            CType type = null;
            if (results == 0)
                type = Value();
            else
                Zero(r.Byte());
            Options o = ReadOptions();
            if (type != null && type.HasBorrow)
                Fail.Invalid("`task.return` result cannot contain a `borrow` type");
            if (o.ReallocType != null || o.PostReturnType != null || o.IsAsync)
                Fail.Invalid("cannot specify `realloc`, `post-return` or `async` for `task.return`");
            string flat = type == null ? "" : type.Flat(o.IsWide);
            if (type != null && (type.HasPlace || flat.Length > CType.MostFlat))
                Need(o, false);
            if (flat.Length > CType.MostFlat)
                flat = o.IsWide ? "l" : "i";
            one.Type = type;
            one.Options = o;
            return flat + ":";
        }

        void NewThread(Builtin one)
        {
            Thing type = At(Sort.CoreType, r.U()),
                table = At(Sort.Table, r.U());
            if (type.Core == null || Letters.Show(type.Core.Function) != "i:")
                Fail.Invalid("the start function of a thread takes one i32 and gives nothing");
#if !WASM_NO_MEMORIES
            if (table.Core != null && table.Core.Wide)
                Fail.Invalid("the table of start functions has places of 64 bits");
#endif
            if (table.Core != null && table.Core.Type != WasmCore.Type.Func)
                Fail.Invalid("the table of start functions is not a table of funcref");
            one.Table = (Table)table.Real;
        }
    }

    // A function that the standard gives to modules, or one that they call outside of their component. What it is says the number that it has in the file; 1 calls a function, 0 one of C# that takes places in memory. One class for all, because each class costs a game as much as some of these functions.
    sealed class Builtin
    {
        public int What,
            Count;
        public Inst Inst;
        public Resource Resource;
        public CType Type;
        public Options Options;
        public ComponentFunction Callee;
        public Instance Around;
        public Table Table;
        public bool IsAsync,
            IsReader;

        static readonly Func<bool> always = () => true;
        static readonly CType[] texts = { new CType(Kind.String) };

        Tasks Tasks
        {
            get { return Inst.Tasks; }
        }

        public long Run(Call c)
        {
            // These also run for a value that crosses.
            switch (What)
            {
                case 4:
                    return (int)Handled(c.Int(0), Resource).Rep;
                case 0x24:
                    if (++Inst.Backpressure == 1 << 16)
                        Fail.Trap("backpressure counter overflow");
                    return 0;
                case 0x25:
                    if (--Inst.Backpressure < 0)
                        Fail.Trap("backpressure counter underflow");
                    return 0;
                case 0x0A:
                    return Tasks.Current.Storage;
                case 0x0B:
                    Tasks.Current.Storage = c.Int(0);
                    return 0;
            }
            Inst.MustLeave();
            Slots handles = Inst.Handles;
            int k = Count > 0 ? c.Int(0) : 0;
            switch (What)
            {
                case 0:
                    return Tasks.Store.CallRaw(Callee.Raw, Around);
                case 1:
                    return CallOut(c);
                case 2:
                    return handles.Add(
                        new Handle
                        {
                            Type = Resource,
                            Rep = k,
                            IsOwned = true,
                        }
                    );
                case 3:
                    return Drop(c, k);
                case 9:
                    Return(c);
                    return 0;
                case 5:
                    Mine().Cancel();
                    return 0;
                case 6:
                    return CancelSubtask(c, k);
                case 0x0D:
                {
                    var one = handles.Get(k) as Subtask;
                    if (one == null)
                        Slots.Wrong(k);
                    if (!one.IsDelivered)
                        Fail.Trap("cannot drop a subtask which has not yet resolved");
                    handles.Remove(k);
                    one.Join(null);
                    return 0;
                }
                case 0x0E:
                case 0x15:
                {
                    End reader = End.Pair(Type, Inst),
                        writer = reader.Other;
                    reader.Index = handles.Add(reader);
                    writer.Index = handles.Add(writer);
                    return (uint)reader.Index | (long)writer.Index << 32;
                }
                case 0x0F:
                case 0x10:
                case 0x16:
                case 0x17:
                    return CopyPart(c, Ended(k, IsReader));
                case 0x11:
                case 0x12:
                case 0x18:
                case 0x19:
                    return CancelCopy(c, Ended(k, IsReader));
                case 0x13:
                case 0x14:
                case 0x1A:
                case 0x1B:
                {
                    End one = Ended(k, IsReader);
                    if (one.IsBusy)
                        Fail.Trap("cannot drop busy " + one.What + ": cannot remove busy " + one.What);
                    if (one.IsFuture && !IsReader && one.State != EndState.Done)
                        Fail.Trap("cannot drop future write end without first writing a value");
                    handles.Remove(k);
                    one.Drop();
                    return 0;
                }
                case 0x2E:
                case 0x2F:
                {
                    End from = Forwarded(k, true);
                    End.Forward(from, Forwarded(c.Int(1), false));
                    return 0;
                }
                case 0x1C:
                    return handles.Add(
                        new ErrorContext
                        {
                            Message = (
                                (TextValue)new Abi(Options, Inst).Lift(texts, new[] { c.Long(0), c.Long(1) }, 2)[0]
                            ).Value,
                        }
                    );
                case 0x1D:
                case 0x1E:
                {
                    var one = handles.Get(k) as ErrorContext;
                    if (one == null)
                        Slots.Wrong(k);
                    if (What == 0x1E)
                        handles.Remove(k);
                    else
                        new Abi(Options, Inst) { IsForHost = true }.Lower(
                            texts,
                            new object[] { one.Message },
                            0,
                            Place(c, 1)
                        );
                    return 0;
                }
                case 0x1F:
                    return handles.Add(new WaitableSet());
                case 0x20:
                case 0x21:
                    return WaitOn(c, Set(k));
                case 0x22:
                    if (Set(k).Items.Count > 0)
                        Fail.Trap("cannot drop waitable set with waitables in it");
                    if (Set(k).Waiting > 0)
                        Fail.Trap("cannot drop waitable set with waiters");
                    handles.Remove(k);
                    return 0;
                case 0x23:
                {
                    var one = handles.Get(k) as Waitable;
                    if (one == null)
                        Slots.Wrong(k);
                    if (one.HasWaiter)
                        Waits();
                    one.Join(c.Int(1) == 0 ? null : Set(c.Int(1)));
                    return 0;
                }
                case 0x26:
                    return Tasks.Current.Index;
                case 0x27:
                    return NewThread(k, c.Int(1));
                case 0x28:
                    Tasks.Later(Suspended(k));
                    return 0;
                case 0x0C:
                case 0x29:
                    return Rest(c, null);
                case 0x2A:
                case 0x2B:
                    return Rest(c, Suspended(k));
                default:
                {
                    var other = (Thread)Inst.Threads.Get(k);
                    if (other == Tasks.Current)
                        Fail.Trap("cannot resume thread which is not suspended");
                    return Rest(c, other.IsReady ? other : null);
                }
            }
        }

        // An argument that is a place or a length in the memory of the options.
        long Place(Call c, int i)
        {
            return Options.IsWide ? c.Long(i) : (uint)c.Int(i);
        }

        WaitableSet Set(int k)
        {
            return WaitableSet.At(Inst, k);
        }

        void Return(Call c)
        {
            Task task = Mine();
            // The text wants the same memory always. The official tests leave it out when the result needs none.
            if (
                !CType.Same(Type, task.F.Type.Result, null)
                || Options.Encoding != task.F.Options.Encoding
                || Options.Memory != null && Options.Memory != task.F.Options.Memory
            )
                Fail.Trap("invalid `task.return` signature and/or options for current task");
            task.Return(
                Type == null
                    ? null
                    : new Abi(Options, Inst) { Task = task, IsForHost = task.IsForHost }.Lift(
                        new[] { Type },
                        All(c),
                        CType.MostFlat
                    )[0]
            );
        }

        long[] All(Call c)
        {
            var all = new long[Count];
            for (int i = 0; i < Count; i++)
                all[i] = c.Long(i);
            return all;
        }

        long CallOut(Call c)
        {
            ComponentFunction f = Callee;
            Options o = Options;
            CType type = Type;
            Inst inst = Inst;
            Tasks tasks = Tasks;
            Thread me = tasks.Current;
            long[] flat = All(c);
            bool async = IsAsync;
            var sub = new Subtask();
            Func<object[]> gives = () =>
            {
                sub.Change(SubtaskState.Started);
                return new Abi(o, inst) { Subtask = sub, IsForHost = f.Host != null }.Lift(
                    type.Of,
                    flat,
                    async ? 4 : CType.MostFlat
                );
            };
            Action<object, bool> takes = (result, cancelled) =>
            {
                if (sub.IsResolved)
                    return;
                if (cancelled)
                {
                    sub.Change(
                        sub.State == SubtaskState.Starting
                            ? SubtaskState.CancelledBeforeStarted
                            : SubtaskState.CancelledBeforeReturned
                    );
                    return;
                }
                if (type.Result != null)
                {
                    bool inMemory = type.Result.Flat(o.IsWide).Length > (async ? 0 : 1);
                    long place = inMemory
                        ? o.IsWide
                            ? flat[Count - 1]
                            : (uint)flat[Count - 1]
                        : -1;
                    long[] all = new Abi(o, inst) { IsForHost = f.Inst == null }.Lower(
                        new[] { type.Result },
                        new[] { result },
                        async ? 0 : 1,
                        place
                    );
                    if (!inMemory)
                        sub.Flat = all;
                }
                sub.Change(SubtaskState.Returned);
            };
            // When the other side stopped or is done.
            Action goOn = () =>
            {
                if (async && !sub.IsResolved)
                {
                    sub.Index = inst.Handles.Add(sub);
                    me.Give((int)sub.State | sub.Index << 4);
                    return;
                }
                Action done = () =>
                {
                    sub.Deliver();
                    if (async)
                        me.Give((int)SubtaskState.Returned);
                    else
                        me.Give(sub.Flat);
                };
                if (sub.IsResolved)
                    done();
                else
                    tasks.Block(() => sub.IsResolved, done);
            };
            if (f.Inst != null)
                return tasks.Pause(c, () =>
                    tasks.Call(f, gives, takes, task =>
                    {
                        sub.Task = task;
                        goOn();
                    })
                );
            // A function of C#.
            if (f.Raw != null)
                return tasks.Pause(c, () => CallAside(f, gives, takes, goOn));
            var host = new HostCall(tasks, type, gives());
            object now = host.Run(f.Host);
            if (!host.IsLater)
            {
                takes(now, false);
                sub.Deliver();
                return async ? (int)SubtaskState.Returned
                    : sub.Flat.Length > 0 ? sub.Flat[0]
                    : 0;
            }
            sub.Host = host;
            Action end = () => takes(host.Result, false);
            if (!async)
                return tasks.Pause(c, () =>
                    tasks.Block(
                        () => host.IsDone,
                        () =>
                        {
                            end();
                            goOn();
                        },
                        true
                    )
                );
            Thread waits = tasks.New(null, inst);
            waits.Then = end;
            tasks.Later(waits, () => host.IsDone || sub.IsResolved);
            return tasks.Pause(c, goOn);
        }

        // A function of C# for modules that a component does not want to wait for: it gets a thread of its own.
        void CallAside(ComponentFunction f, Func<object[]> gives, Action<object, bool> takes, Action goOn)
        {
            Tasks tasks = Tasks;
            Inst inst = Inst;
            Thread one = tasks.New(null, inst);
            one.Then = () =>
            {
                var plain = new Options();
                if (Scope.AnyPlace(f.Type.Of) || f.Type.Result != null && f.Type.Result.HasPlace)
                    Fail.Trap("a C# function for modules cannot take texts or lists when it is called with `async`");
                long[] flat = new Abi(plain, inst).Lower(f.Type.Of, gives(), CType.MostFlat);
                tasks.Run(f.Raw, flat, r =>
                    takes(r.Length > 0 ? new Abi(plain, inst).Lift(new[] { f.Type.Result }, r, 1)[0] : null, false)
                );
            };
            tasks.Resume(one, goOn);
        }

        // The task that runs, which has to be one that says itself when it is done.
        Task Mine()
        {
            Task task = Tasks.Current.Task;
            if (task == null || !task.F.Options.IsAsync)
                Fail.Trap(
                    "invalid `task.return` signature and/or options for current task: it was not lifted with `async`"
                );
            return task;
        }

        long CancelSubtask(Call c, int k)
        {
            var one = Inst.Handles.Get(k) as Subtask;
            if (one == null)
                Slots.Wrong(k);
            if (one.IsDelivered)
                Fail.Trap("`subtask.cancel` called after terminal status delivered");
            if (one.IsCancelling)
                Fail.Trap("`subtask.cancel` called more than once");
            if (one.Set != null)
                Waits();
            if (one.IsResolved)
                return one.TakeEvent();
            one.IsCancelling = true;
            if (one.Task == null)
            {
                // A function of C# may hear of it. What it still gives does not count.
                if (one.Host != null)
                    one.Host.IsCancelled = true;
                one.Change(SubtaskState.CancelledBeforeReturned);
                return one.TakeEvent();
            }
            Thread me = Tasks.Current;
            one.HasWaiter = true;
            return Tasks.Pause(c, () =>
                Tasks.Cancel(one.Task, () =>
                {
                    Action end = () =>
                    {
                        one.HasWaiter = false;
                        me.Give(one.IsResolved ? one.TakeEvent() : -1);
                    };
                    if (IsAsync || one.IsResolved)
                        end();
                    else
                        Tasks.Block(() => one.IsResolved, end);
                })
            );
        }

        static void Waits()
        {
            Fail.Trap("waitable cannot be used synchronously while added to a waitable set");
        }

        // ---- resources

        Handle Handled(int k, Resource type)
        {
            var one = Inst.Handles.Get(k) as Handle;
            if (one == null || one.Type != type)
                Slots.Wrong(k);
            return one;
        }

        long Drop(Call c, int k)
        {
            Resource type = Resource;
            Handle one = Handled(k, type);
            if (one.Lends > 0)
                Fail.Trap("cannot remove owned resource while borrowed");
            Inst.Handles.Remove(k);
            if (!one.IsOwned)
            {
                one.Scope.Borrows--;
                return 0;
            }
            return type.Drop == null && type.Dropped == null
                ? 0
                : Tasks.Pause(c, () => Tasks.Drop(type, one.Rep, () => Tasks.Current.Give()));
        }

        // ---- streams and futures

        End Ended(int k, bool isReader)
        {
            var one = Inst.Handles.Get(k) as End;
            if (one == null || !one.Is(Type, isReader))
                Slots.Wrong(k);
            return one;
        }

        End Forwarded(int k, bool isReader)
        {
            End one = Ended(k, isReader);
            one.MustRest("forward");
            if (one.Set != null)
                Fail.Trap("cannot forward " + one.What + " while it's in a waitable set");
            Inst.Handles.Remove(k);
            one.Index = 0;
            return one;
        }

        long CopyPart(Call c, End one)
        {
            Options o = Options;
            one.MustRest(IsReader ? "read from" : "write to", true);
            if (one.Set != null && !IsAsync)
                Waits();
            long place = Place(c, 1),
                count = one.IsFuture ? 1 : Place(c, 2);
            if (count < 0 || count > Slots.Most)
                Fail.Trap("stream read/write count too large");
            var part = new Part
            {
                Type = one.Type,
                Count = (int)count,
                Abi = new Abi(o, Inst),
                Place = place,
            };
            if (one.Type != null)
            {
                if ((place & one.Type.Align(o.IsWide) - 1) != 0)
                    Fail.Trap("buffer pointer not aligned");
                if (place < 0 || place > o.Memory.Size || place + count * one.Type.Size(o.IsWide) > o.Memory.Size)
                    Fail.Trap("buffer pointer out of bounds of memory");
            }
            one.Copy(part);
            return Event(c, one);
        }

        long CancelCopy(Call c, End one)
        {
            if (one.State != EndState.Copying)
                Fail.Trap("cannot cancel: no copy is active on the " + one.What);
            if (one.HasWaiter)
                Fail.Trap("cannot cancel a synchronous copy");
            if (one.Set != null && !IsAsync)
                Waits();
            one.Cancel();
            return Event(c, one);
        }

        // What happened to it, now or, when nobody wants to wait, later.
        long Event(Call c, Waitable one)
        {
            if (one.HasEvent)
                return one.TakeEvent();
            if (IsAsync)
                return -1;
            Thread me = Tasks.Current;
            one.HasWaiter = true;
            return Tasks.Pause(c, () =>
                Tasks.Block(
                    () => one.HasEvent,
                    () =>
                    {
                        one.HasWaiter = false;
                        me.Give(one.TakeEvent());
                    }
                )
            );
        }

        long WaitOn(Call c, WaitableSet set)
        {
            Options o = Options;
            long place = Place(c, 1);
            Func<int> take = () =>
            {
                Waitable one = set.IsReady ? set.Take() : null;
                int payload = one == null ? 0 : one.TakeEvent();
                if ((place & 3) != 0)
                    Fail.Trap("pointer not aligned");
                if (place + 8 > o.Memory.Size || place < 0)
                    Fail.Trap("pointer not in bounds of memory");
                Memory.Set(o.Memory.Words, place, 4, one == null ? 0 : one.Index);
                Memory.Set(o.Memory.Words, place + 4, 4, payload);
                return one == null ? 0 : one.Code;
            };
            if (What == 0x21 || set.IsReady)
                return take();
            Thread me = Tasks.Current;
            set.Waiting++;
            return Tasks.Pause(c, () =>
                Tasks.Block(
                    () => set.IsReady,
                    () =>
                    {
                        set.Waiting--;
                        me.Give(take());
                    }
                )
            );
        }

        // ---- threads

        // Stops the thread that runs, for another one or for whoever is ready.
        long Rest(Call c, Thread other)
        {
            Func<bool> ready = What == 0x0C || What == 0x2B || What == 0x2D ? always : null;
            Thread me = Tasks.Current;
            Action then = () => me.Give(0);
            return Tasks.Pause(c, () =>
            {
                if (other == null)
                    Tasks.Block(ready, then);
                else
                    Tasks.Switch(other, ready, then);
            });
        }

        Thread Suspended(int k)
        {
            var one = (Thread)Inst.Threads.Get(k);
            if (!one.IsSuspended)
                Fail.Trap("cannot resume thread which is not suspended");
            return one;
        }

        long NewThread(int k, long argument)
        {
            if ((uint)k >= (uint)Table.Length)
                Fail.Trap("undefined element: table index is out of bounds");
            Function f = Table[k];
            if (f == null)
                Fail.Trap("uninitialized element");
            if (f.Signature != "i:")
                Fail.Trap("indirect call type mismatch: start function does not match expected type");
            Tasks tasks = Tasks;
            Thread one = tasks.New(tasks.Current.Task, Inst);
            one.IsSuspended = true;
            one.Index = Inst.Threads.Add(one);
            one.Then = () => tasks.Run(f, new[] { argument }, r =>
                {
                    Inst.Threads.Remove(one.Index);
                    tasks.End();
                });
            return one.Index;
        }
    }
}
#endif
