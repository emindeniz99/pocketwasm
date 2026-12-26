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
            switch (what)
            {
                case 0:
                {
                    Zero(r.Byte());
                    int f = r.U();
                    Options o = ReadOptions();
                    return Lifted(At(Sort.CoreFunc, f), o, Expect(At(Sort.Type, r.U()), Kind.Func));
                }
                case 1:
                {
                    Zero(r.Byte());
                    int f = r.U();
                    return Lowered(At(Sort.Func, f), ReadOptions());
                }
                case 2:
                {
                    Resource type = Mine();
                    return Core("i:i", c =>
                    {
                        inst.MustLeave();
                        return inst.Handles.Add(
                            new Handle
                            {
                                Type = type,
                                Rep = c.Int(0),
                                IsOwned = true,
                            }
                        );
                    });
                }
                case 3:
                {
                    Resource type = Expect(At(Sort.Type, r.U()), Kind.Resource).Resource;
                    return Core("i:", c => Drop(c, type));
                }
                case 4:
                {
                    Resource type = Mine();
                    return Core("i:i", c => (int)Handled(c.Int(0), type).Rep);
                }
                case 0x24:
                    return Core(":", c =>
                    {
                        if (++inst.Backpressure == 1 << 16)
                            Fail.Trap("backpressure counter overflow");
                        return 0;
                    });
                case 0x25:
                    return Core(":", c =>
                    {
                        if (--inst.Backpressure < 0)
                            Fail.Trap("backpressure counter underflow");
                        return 0;
                    });
                case 9:
                    return TaskReturn();
                case 5:
                    return Core(":", c =>
                    {
                        Task task = Mine(c);
                        task.Cancel();
                        return 0;
                    });
                case 0x0A:
                    Context();
                    return Core(":i", c => inst.Tasks.Current.Storage);
                case 0x0B:
                    Context();
                    return Core("i:", c =>
                    {
                        inst.Tasks.Current.Storage = c.Int(0);
                        return 0;
                    });
                case 6:
                {
                    bool async = Async();
                    return Core("i:i", c => CancelSubtask(c, async));
                }
                case 0x0D:
                    return Core("i:", c =>
                    {
                        inst.MustLeave();
                        int k = c.Int(0);
                        var one = inst.Handles.Get(k) as Subtask;
                        if (one == null)
                            Slots.Wrong(k);
                        if (!one.IsDelivered)
                            Fail.Trap("cannot drop a subtask which has not yet resolved");
                        inst.Handles.Remove(k);
                        one.Join(null);
                        return 0;
                    });
                case 0x0E:
                case 0x15:
                {
                    CType type = OfStream(what >= 0x15);
                    return Core(":l", c =>
                    {
                        inst.MustLeave();
                        End reader = End.Pair(type, inst),
                            writer = reader.Other;
                        reader.Index = inst.Handles.Add(reader);
                        writer.Index = inst.Handles.Add(writer);
                        return (uint)reader.Index | (long)writer.Index << 32;
                    });
                }
                case 0x0F:
                case 0x10:
                case 0x16:
                case 0x17:
                {
                    bool isFuture = what >= 0x16,
                        isReader = what == 0x0F || what == 0x16;
                    CType type = OfStream(isFuture);
                    Options o = ReadOptions();
                    if (type.Of.Length > 0)
                    {
                        Need(o, isReader && type.Of[0].HasPlace);
                    }
                    if (o.PostReturnType != null || o.CallbackType != null)
                        Fail.Invalid("canonical option `post-return` or `callback` cannot be specified here");
                    string pointer = o.IsWide ? "l" : "i";
                    return Core("i" + pointer + (isFuture ? "" : pointer) + ":i", c => CopyPart(c, type, o, isReader));
                }
                case 0x11:
                case 0x12:
                case 0x18:
                case 0x19:
                {
                    CType type = OfStream(what >= 0x18);
                    bool async = Async(),
                        isReader = what == 0x11 || what == 0x18;
                    return Core("i:i", c => CancelCopy(c, type, async, isReader));
                }
                case 0x13:
                case 0x14:
                case 0x1A:
                case 0x1B:
                {
                    CType type = OfStream(what >= 0x1A);
                    bool isReader = what == 0x13 || what == 0x1A;
                    return Core("i:", c =>
                    {
                        inst.MustLeave();
                        End one = Ended(c.Int(0), type, isReader);
                        string name = one.IsFuture ? "future" : "stream";
                        if (one.IsBusy)
                            Fail.Trap("cannot drop busy " + name + ": cannot remove busy " + name);
                        if (one.IsFuture && !isReader && one.State != EndState.Done)
                            Fail.Trap("cannot drop future write end without first writing a value");
                        inst.Handles.Remove(c.Int(0));
                        one.Drop();
                        return 0;
                    });
                }
                case 0x2E:
                case 0x2F:
                {
                    CType type = OfStream(what == 0x2F);
                    return Core("ii:", c =>
                    {
                        inst.MustLeave();
                        End from = Forwarded(c.Int(0), type, true),
                            to = Forwarded(c.Int(1), type, false);
                        End.Forward(from, to);
                        return 0;
                    });
                }
                case 0x1C:
                {
                    Options o = ReadOptions();
                    Need(o, false);
                    return Core(o.IsWide ? "ll:i" : "ii:i", c =>
                    {
                        inst.MustLeave();
                        return inst.Handles.Add(
                            new ErrorContext
                            {
                                Message = (
                                    (TextValue)new Abi(o, inst).Lift(texts, new[] { c.Long(0), c.Long(1) }, 2)[0]
                                ).Value,
                            }
                        );
                    });
                }
                case 0x1D:
                {
                    Options o = ReadOptions();
                    Need(o, true);
                    return Core(o.IsWide ? "il:" : "ii:", c =>
                    {
                        inst.MustLeave();
                        var one = inst.Handles.Get(c.Int(0)) as ErrorContext;
                        if (one == null)
                            Slots.Wrong(c.Int(0));
                        new Abi(o, inst) { IsForHost = true }.Lower(
                            texts,
                            new object[] { one.Message },
                            0,
                            o.IsWide ? c.Long(1) : (uint)c.Int(1)
                        );
                        return 0;
                    });
                }
                case 0x1E:
                    return Core("i:", c =>
                    {
                        inst.MustLeave();
                        if (!(inst.Handles.Get(c.Int(0)) is ErrorContext))
                            Slots.Wrong(c.Int(0));
                        inst.Handles.Remove(c.Int(0));
                        return 0;
                    });
                case 0x1F:
                    return Core(":i", c =>
                    {
                        inst.MustLeave();
                        return inst.Handles.Add(new WaitableSet());
                    });
                case 0x20:
                case 0x21:
                {
                    Zero(r.Byte());
                    Options o = OfMemory(r.U());
                    return Core(o.IsWide ? "il:i" : "ii:i", c => WaitOn(c, o, what == 0x20));
                }
                case 0x22:
                    return Core("i:", c =>
                    {
                        inst.MustLeave();
                        int k = c.Int(0);
                        WaitableSet one = inst.Handles.Get(k) as WaitableSet ?? WaitableSet.Wrong(k);
                        if (one.Items.Count > 0)
                            Fail.Trap("cannot drop waitable set with waitables in it");
                        if (one.Waiting > 0)
                            Fail.Trap("cannot drop waitable set with waiters");
                        inst.Handles.Remove(k);
                        return 0;
                    });
                case 0x23:
                    return Core("ii:", c =>
                    {
                        inst.MustLeave();
                        int k = c.Int(0),
                            to = c.Int(1);
                        var one = inst.Handles.Get(k) as Waitable;
                        if (one == null)
                            Slots.Wrong(k);
                        if (one.HasWaiter)
                            Waits();
                        one.Join(to == 0 ? null : inst.Handles.Get(to) as WaitableSet ?? WaitableSet.Wrong(to));
                        return 0;
                    });
                case 0x0C:
                    Zero(r.Byte());
                    return Core(":i", c =>
                    {
                        inst.MustLeave();
                        return Rest(c, always);
                    });
                case 0x26:
                    return Core(":i", c =>
                    {
                        inst.MustLeave();
                        return inst.Tasks.Current.Index;
                    });
                case 0x27:
                    return NewThread();
                case 0x28:
                    return Core("i:", c =>
                    {
                        inst.MustLeave();
                        inst.Tasks.Later(Suspended(c.Int(0)));
                        return 0;
                    });
                case 0x29:
                    Zero(r.Byte());
                    return Core(":i", c =>
                    {
                        inst.MustLeave();
                        return Rest(c, null);
                    });
                case 0x2A:
                case 0x2B:
                    Zero(r.Byte());
                    return Core("i:i", c =>
                    {
                        inst.MustLeave();
                        return Rest(c, what == 0x2A ? null : always, Suspended(c.Int(0)));
                    });
                case 0x2C:
                case 0x2D:
                    Zero(r.Byte());
                    return Core("i:i", c =>
                    {
                        inst.MustLeave();
                        var other = (Thread)inst.Threads.Get(c.Int(0));
                        if (other == inst.Tasks.Current)
                            Fail.Trap("cannot resume thread which is not suspended");
                        return Rest(c, what == 0x2C ? null : always, other.IsReady ? other : null);
                    });
                default:
                    Fail.Malformed("invalid leading byte for canonical function");
                    return null;
            }
        }

        static readonly Func<bool> always = () => true;
        static readonly CType[] texts = { new CType(Kind.String) };

        Tasks Tasks
        {
            get { return inst.Tasks; }
        }

        // A function that modules of the component can import.
        Thing Core(string signature, HostFunction f)
        {
            FuncType type = Letters.Parse(signature);
            if (!IsReal)
                return new Thing
                {
                    Sort = Sort.CoreFunc,
                    Core = new Item { Function = type },
                };
            Store store = Tasks.Store;
            return new Thing { Sort = Sort.CoreFunc, Real = new Function(store, store.Intern(type), null, f) };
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
            if (!defined.Contains(one))
                Fail.Invalid("the type index is not a local resource");
            return one;
        }

        CType OfStream(bool isFuture)
        {
            CType type = At(Sort.Type, r.U()).Type;
            if (type.Kind != (isFuture ? Kind.Future : Kind.Stream))
                Fail.Invalid(isFuture ? "`future` requires a future type" : "`stream` requires a stream type");
            return type;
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

        static bool AnyPlace(CType[] types)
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
            if (IsReal && f.Raw != null && !async)
            {
                Instance caller = Tasks.Around(o.Memory);
                return Core(signature, c =>
                {
                    inst.MustLeave();
                    return Tasks.Store.CallRaw(f.Raw, caller);
                });
            }
            int count = signature.IndexOf(':');
            return Core(signature, c => CallOut(c, f, o, type, count));
        }

        long CallOut(Call c, ComponentFunction f, Options o, CType type, int count)
        {
            inst.MustLeave();
            Tasks tasks = Tasks;
            Thread me = tasks.Current;
            var flat = new long[count];
            for (int i = 0; i < count; i++)
                flat[i] = c.Long(i);
            bool async = o.IsAsync;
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
                            ? flat[count - 1]
                            : (uint)flat[count - 1]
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
            Thread one = tasks.New(null, inst);
            one.Then = () =>
            {
                var plain = new Options();
                if (AnyPlace(f.Type.Of) || f.Type.Result != null && f.Type.Result.HasPlace)
                    Fail.Trap("a C# function for modules cannot take texts or lists when it is called with `async`");
                long[] flat = new Abi(plain, inst).Lower(f.Type.Of, gives(), CType.MostFlat);
                tasks.Run(f.Raw, flat, r =>
                    takes(r.Length > 0 ? new Abi(plain, inst).Lift(new[] { f.Type.Result }, r, 1)[0] : null, false)
                );
            };
            tasks.Resume(one, goOn);
        }

        Thing TaskReturn()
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
            return Core(flat + ":", c =>
            {
                Task task = Mine(c);
                // The text wants the same memory always. The official tests leave it out when the result needs none.
                if (
                    !CType.Same(type, task.F.Type.Result, null)
                    || o.Encoding != task.F.Options.Encoding
                    || o.Memory != null && o.Memory != task.F.Options.Memory
                )
                    Fail.Trap("invalid `task.return` signature and/or options for current task");
                var all = new long[flat.Length];
                for (int i = 0; i < all.Length; i++)
                    all[i] = c.Long(i);
                task.Return(
                    type == null
                        ? null
                        : new Abi(o, inst) { Task = task, IsForHost = task.IsForHost }.Lift(
                            new[] { type },
                            all,
                            CType.MostFlat
                        )[0]
                );
                return 0;
            });
        }

        // The task that runs, which has to be one that says itself when it is done.
        Task Mine(Call c)
        {
            inst.MustLeave();
            Task task = Tasks.Current.Task;
            if (task == null || !task.F.Options.IsAsync)
                Fail.Trap(
                    "invalid `task.return` signature and/or options for current task: it was not lifted with `async`"
                );
            return task;
        }

        long CancelSubtask(Call c, bool async)
        {
            inst.MustLeave();
            int k = c.Int(0);
            var one = inst.Handles.Get(k) as Subtask;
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
                    if (async || one.IsResolved)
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
            var one = inst.Handles.Get(k) as Handle;
            if (one == null || one.Type != type)
                Slots.Wrong(k);
            return one;
        }

        long Drop(Call c, Resource type)
        {
            inst.MustLeave();
            int k = c.Int(0);
            Handle one = Handled(k, type);
            if (one.Lends > 0)
                Fail.Trap("cannot remove owned resource while borrowed");
            inst.Handles.Remove(k);
            if (!one.IsOwned)
            {
                one.Scope.Borrows--;
                return 0;
            }
            return type.Drop == null && type.Dropped == null
                ? 0
                : Tasks.Pause(c, () => Tasks.Drop(type, one.Rep, () => Give()));
        }

        void Give()
        {
            Tasks.Current.Give();
        }

        // ---- streams and futures

        End Ended(int k, CType type, bool isReader)
        {
            var one = inst.Handles.Get(k) as End;
            if (one == null || !one.Is(type, isReader))
                Slots.Wrong(k);
            return one;
        }

        End Forwarded(int k, CType type, bool isReader)
        {
            End one = Ended(k, type, isReader);
            one.MustRest("forward");
            if (one.Set != null)
                Fail.Trap("cannot forward " + (one.IsFuture ? "future" : "stream") + " while it's in a waitable set");
            inst.Handles.Remove(k);
            one.Index = 0;
            return one;
        }

        long CopyPart(Call c, CType type, Options o, bool isReader)
        {
            inst.MustLeave();
            End one = Ended(c.Int(0), type, isReader);
            one.MustRest(isReader ? "read from" : "write to", true);
            if (one.Set != null && !o.IsAsync)
                Waits();
            long place = o.IsWide ? c.Long(1) : (uint)c.Int(1),
                count = one.IsFuture ? 1
                : o.IsWide ? c.Long(2)
                : (uint)c.Int(2);
            if (count < 0 || count > Slots.Most)
                Fail.Trap("stream read/write count too large");
            var part = new Part
            {
                Type = one.Type,
                Count = (int)count,
                Abi = new Abi(o, inst) { },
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
            return Event(c, one, o.IsAsync);
        }

        long CancelCopy(Call c, CType type, bool async, bool isReader)
        {
            inst.MustLeave();
            End one = Ended(c.Int(0), type, isReader);
            if (one.State != EndState.Copying)
                Fail.Trap("cannot cancel: no copy is active on the " + (one.IsFuture ? "future" : "stream"));
            if (one.HasWaiter)
                Fail.Trap("cannot cancel a synchronous copy");
            if (one.Set != null && !async)
                Waits();
            one.Cancel();
            return Event(c, one, async);
        }

        // What happened to it, now or, when nobody wants to wait, later.
        long Event(Call c, Waitable one, bool async)
        {
            if (one.HasEvent)
                return one.TakeEvent();
            if (async)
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

        long WaitOn(Call c, Options o, bool waits)
        {
            inst.MustLeave();
            int k = c.Int(0);
            long place = o.IsWide ? c.Long(1) : (uint)c.Int(1);
            WaitableSet set = inst.Handles.Get(k) as WaitableSet ?? WaitableSet.Wrong(k);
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
            if (!waits || set.IsReady)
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
        long Rest(Call c, Func<bool> ready, Thread other = null)
        {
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
            var one = (Thread)inst.Threads.Get(k);
            if (!one.IsSuspended)
                Fail.Trap("cannot resume thread which is not suspended");
            return one;
        }

        Thing NewThread()
        {
            Thing type = At(Sort.CoreType, r.U());
            Thing table = At(Sort.Table, r.U());
            if (type.Core == null || Letters.Show(type.Core.Function) != "i:")
                Fail.Invalid("the start function of a thread takes one i32 and gives nothing");
#if !WASM_NO_MEMORIES
            if (table.Core != null && table.Core.Wide)
                Fail.Invalid("the table of start functions has places of 64 bits");
#endif
            if (table.Core != null && table.Core.Type != WasmCore.Type.Func)
                Fail.Invalid("the table of start functions is not a table of funcref");
            return Core("ii:i", c =>
            {
                inst.MustLeave();
                var all = (Table)table.Real;
                int k = c.Int(0);
                if ((uint)k >= (uint)all.Length)
                    Fail.Trap("undefined element: table index is out of bounds");
                Function f = all[k];
                if (f == null)
                    Fail.Trap("uninitialized element");
                if (f.Signature != "i:")
                    Fail.Trap("indirect call type mismatch: start function does not match expected type");
                long argument = c.Int(1);
                Tasks tasks = Tasks;
                Thread one = tasks.New(tasks.Current.Task, inst);
                one.IsSuspended = true;
                one.Index = inst.Threads.Add(one);
                one.Then = () => tasks.Run(f, new[] { argument }, r =>
                    {
                        inst.Threads.Remove(one.Index);
                        tasks.End();
                    });
                return one.Index;
            });
        }
    }
}
#endif
