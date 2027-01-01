#if WASM_COMPONENTS && !WASM_NO_ASYNC
using System;
using System.Collections.Generic;

namespace PocketWasm
{
    // What a component can wait for: the end of a call, or the next step of a stream or future.
    abstract class Waitable
    {
        // What kind of event it has, and its number in the instance.
        public int Code,
            Index;
        public WaitableSet Set;

        // Those of the set that have an event, in a row.
        public Waitable Next,
            Previous;

        // Whether a thread waits for it alone.
        public bool HasWaiter;
        bool hasEvent;

        public bool HasEvent
        {
            get { return hasEvent; }
        }

        protected void Tell()
        {
            if (!hasEvent && Set != null)
                Set.Put(this);
            hasEvent = true;
        }

        public int TakeEvent()
        {
            if (hasEvent && Set != null)
                Set.Take(this);
            hasEvent = false;
            return Event();
        }

        // What happened, as the module sees it.
        protected abstract int Event();

        public void Join(WaitableSet set)
        {
            if (Set != null)
            {
                Set.Count--;
                if (hasEvent)
                    Set.Take(this);
            }
            Set = set;
            if (set != null)
            {
                set.Count++;
                if (hasEvent)
                    set.Put(this);
            }
        }
    }

    // What waits together. Those with an event stand in a row, and the first one goes first: nobody looks through the others, for a component can have a hundred thousand of them.
    sealed class WaitableSet
    {
        // How many are in it, and how many threads wait for it.
        public int Count,
            Waiting;
        public Waitable First;
        Waitable last;

        public bool IsReady
        {
            get { return First != null; }
        }

        public void Put(Waitable one)
        {
            one.Previous = last;
            if (last == null)
                First = one;
            else
                last.Next = one;
            last = one;
        }

        public void Take(Waitable one)
        {
            if (one.Previous == null)
                First = one.Next;
            else
                one.Previous.Next = one.Next;
            if (one.Next == null)
                last = one.Previous;
            else
                one.Next.Previous = one.Previous;
            one.Next = one.Previous = null;
        }

        public static WaitableSet At(Inst inst, int k)
        {
            var one = inst.Handles.Get(k) as WaitableSet;
            if (one == null)
                Slots.Wrong(k);
            return one;
        }
    }

    // Where values of a stream come from or go to: the memory of a module, or a list of C#.
    sealed class Part
    {
        public Abi Abi;
        public CType Type;
        public long Place;
        public int Count,
            Done;

        // Of C#: what it gives, or what it got so far.
        public object Values;

        public int Rest
        {
            get { return Count - Done; }
        }

        // C# or a component is on the other side: a text and an option look different there.
        public void Meet(Part other)
        {
            if (Abi != null)
                Abi.IsForHost = other.Abi == null;
        }

        public object Read(int n)
        {
            object r = null;
            if (Abi == null)
            {
                if (Type != null)
                {
                    r = Slice((Array)Values, Done, n);
                }
            }
            else if (Type != null)
                r = Abi.LiftMany(Type, Place + Done * Type.Size(Abi.IsWide), n);
            Done += n;
            return r;
        }

        public void Write(object values, int n)
        {
            if (Abi == null)
            {
                if (Type != null)
                    Join((Array)values, n);
            }
            else if (Type != null)
                Abi.LowerMany(Type, values, Place + Done * Type.Size(Abi.IsWide));
            Done += n;
        }

        // The first so many of what it got. The list has room for more.
        public Array Got()
        {
            return Slice((Array)Values, 0, Done);
        }

        static Array Slice(Array all, int from, int n)
        {
            if (from == 0 && n == all.Length)
                return all;
            Array r = Like(all, n);
            Array.Copy(all, from, r, 0, n);
            return r;
        }

        // The list grows to twice its size, or bytes that come one by one would be copied anew each time.
        void Join(Array more, int n)
        {
            var all = (Array)Values;
            if (all == null)
            {
                Values = more;
                return;
            }
            if (Done + n > all.Length)
            {
                Array r = Like(all, (int)Math.Min(Count, (Done + n) * 2L));
                Array.Copy(all, r, Done);
                Values = all = r;
            }
            Array.Copy(more, 0, all, Done, n);
        }

        static Array Like(Array all, int n)
        {
            for (Kind kind = Kind.S8; kind <= Kind.F64; kind++)
            {
                Array r = Abi.Numbers(kind, 0);
                if (r.GetType() == all.GetType())
                    return Abi.Numbers(kind, n);
            }
            return new object[n];
        }
    }

    enum EndState
    {
        Idle,
        Copying,
        Cancelling,
        Done,
    }

    // One end of a stream or future. A value goes straight from the one that writes to the one that reads, when both are there.
    sealed class End : Waitable
    {
        // The type of the values, or null when there are none and only the moment counts.
        public readonly CType Type;
        public readonly bool IsFuture,
            IsReader;
        public EndState State;

        // The other end, or null when it is gone.
        public End Other;
        public Part Part;

        // The instance that has it. Null for C#, or on the way.
        public Inst Owner;
        int progress;

        End(CType type, bool isFuture, bool isReader, Inst owner)
        {
            Type = type;
            IsFuture = isFuture;
            IsReader = isReader;
            Owner = owner;
            Code = (isFuture ? 4 : 2) + (isReader ? 0 : 1);
        }

        // Makes both and gives the one that reads.
        public static End Pair(CType type, Inst owner)
        {
            CType its = type.Of.Length > 0 ? type.Of[0] : null;
            End reader = new End(its, type.Kind == Kind.Future, true, owner),
                writer = new End(its, type.Kind == Kind.Future, false, owner);
            reader.Other = writer;
            writer.Other = reader;
            return reader;
        }

        public string What
        {
            get { return IsFuture ? "future" : "stream"; }
        }

        // Whether it is of the type that a module says.
        public bool Is(CType type, bool isReader, Tasks tasks)
        {
            return IsReader == isReader
                && IsFuture == (type.Kind == Kind.Future)
                && tasks.Same(Type, type.Of.Length > 0 ? type.Of[0] : null);
        }

        public bool IsBusy
        {
            get { return State == EndState.Copying || State == EndState.Cancelling; }
        }

        // Before it can be read, written or given away.
        public void MustRest(string verb, bool isCopy = false)
        {
            if (State == EndState.Done)
                Fail.Trap(
                    "cannot "
                        + verb
                        + " "
                        + What
                        + " after "
                        + (
                            !IsFuture
                                ? "being notified that the " + (IsReader ? "writable" : "readable") + " end dropped"
                            : IsReader ? "previous read succeeded"
                            : "previous write succeeded or readable end dropped"
                        )
                );
            if (State != EndState.Idle)
                Fail.Trap(
                    isCopy
                        ? "cannot have concurrent operations active on a future/stream"
                        : "cannot " + verb + " busy " + What
                );
        }

        public void Copy(Part part)
        {
            State = EndState.Copying;
            if (Other == null)
                return;
            Part its = Other.Part;
            if (its == null)
            {
                Part = part;
                return;
            }
            if (Owner != null && Owner == Other.Owner && Type != null && !CType.IsNumber(Type.Kind))
                Fail.Trap("cannot read from and write to intra-component future/stream with non-numeric payload");
            if (part.Rest > 0 && its.Rest > 0)
            {
                int n = Math.Min(part.Rest, its.Rest);
                part.Meet(its);
                its.Meet(part);
                if (IsReader)
                    part.Write(its.Read(n), n);
                else
                    its.Write(part.Read(n), n);
                Notify(part.Done);
                Other.Notify(its.Done);
                if (its.Rest == 0)
                    Other.Part = null;
            }
            else if (part.Rest > 0 || IsReader && its.Rest == 0)
            {
                Other.Notify(0);
                Other.Part = null;
                Part = part;
            }
            else
                Notify(0);
        }

        void Notify(int count)
        {
            progress = count;
            Tell();
        }

        protected override int Event()
        {
            const int completed = 0,
                dropped = 1,
                cancelled = 2;
            if (IsFuture)
            {
                Part = null;
                if (progress == 1 || Other == null)
                    State = EndState.Done;
                else
                {
                    State = EndState.Idle;
                    return cancelled;
                }
                return progress == 1 ? completed : dropped;
            }
            Part = null;
            int how =
                Other == null ? dropped
                : State == EndState.Cancelling ? cancelled
                : completed;
            State = Other == null ? EndState.Done : EndState.Idle;
            return how | progress << 4;
        }

        public void Cancel()
        {
            State = EndState.Cancelling;
            if (!HasEvent)
                Notify(0);
        }

        public void Drop()
        {
            if (Other != null)
            {
                End its = Other;
                its.Other = null;
                Other = null;
                if (its.State != EndState.Done && !its.HasEvent)
                    its.Notify(0);
            }
            Join(null);
        }

        // What comes out of this one goes into the other one, without anybody in between.
        public static void Forward(End from, End to)
        {
            if (from.Other == to || from.Other == null || to.Other == null)
            {
                from.Drop();
                to.Drop();
                return;
            }
            End writer = from.Other,
                reader = to.Other;
            writer.Other = reader;
            reader.Other = writer;
            if (writer.Part == null || reader.Part == null)
                return;
            End less = reader.Part.Rest < writer.Part.Rest ? reader : writer;
            Part part = less.Part;
            less.Part = null;
            less.Copy(part);
        }

        // ---- on its way

        public static End Lift(Inst inst, int k, CType type)
        {
            var one = inst.Handles.Get(k) as End;
            if (one == null || !one.Is(type, true, inst.Tasks))
                Slots.Wrong(k);
            one.MustRest("lift");
            if (one.Set != null)
                Fail.Trap("cannot lift " + one.What + " while it's in a waitable set");
            inst.Handles.Remove(k);
            one.Owner = null;
            one.Index = 0;
            return one;
        }

        public static int Lower(Inst inst, End one)
        {
            one.Owner = inst;
            return one.Index = inst.Handles.Add(one);
        }
    }
}
#endif
