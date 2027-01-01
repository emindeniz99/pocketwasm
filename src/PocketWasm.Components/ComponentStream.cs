#if WASM_COMPONENTS && !WASM_NO_ASYNC
using System;

namespace PocketWasm
{
    /// <summary>
    /// C#'s end of a stream or a future of a component: one reads, or one writes. Nothing here waits. Ask again in the next frame, after the component had time to run.
    /// </summary>
    public sealed class ComponentStream
    {
        readonly Tasks tasks;
        End end;
        Part part;
        bool isLeft;

        internal ComponentStream(Tasks tasks, End end)
        {
            this.tasks = tasks;
            this.end = end;
            tasks.Open++;
        }

        // No component waits for this end any more.
        void Leave()
        {
            if (!isLeft)
                tasks.Open--;
            isLeft = true;
        }

        // The end that reads, and the other one. at: which part of all has the type, or below 0 for all itself. A component says what there is, or that there is nothing.
        internal static ComponentStream Pair(Tasks tasks, CType all, int at, out ComponentStream writer)
        {
            CType type =
                at < 0 ? all
                : all != null && at < all.Of.Length ? all.Of[at]
                : null;
            if (type == null || type.Kind != Kind.Stream && type.Kind != Kind.Future)
                Fail.Trap("the type there is no stream and no future");
            End reader = End.Pair(type, null);
            writer = new ComponentStream(tasks, reader.Other);
            return new ComponentStream(tasks, reader);
        }

        /// <summary>Whether the other end is gone, or a future has its value. Nothing more comes or can be written.</summary>
        public bool IsClosed { get; private set; }

        /// <summary>Whether what was written last has not been taken yet.</summary>
        public bool IsBusy
        {
            get
            {
                Look();
                return part != null;
            }
        }

        // What happened since the last time. Gives the part that is done, or null.
        Part Look()
        {
            Part was = null;
            while (end != null && end.HasEvent)
            {
                end.TakeEvent();
                was = part;
                part = null;
                if (end.State == EndState.Done)
                {
                    IsClosed = true;
                    Leave();
                }
                else if (!end.IsReader && was != null && was.Rest > 0)
                    // The component took only some of the values, and gets the others when it reads again.
                    Copy(was);
            }
            return was;
        }

        // Texts and lists for a component that waits for them need memory of it. A slice can have ended in the middle of its allocator, so then they wait for a turn, as calls do.
        void Copy(Part one)
        {
            part = one;
            if (
                end.IsReader
                || end.Type == null
                || CType.IsNumber(end.Type.Kind)
                || end.Other?.Part?.Abi == null
                || tasks.Current == null
                || tasks.InGame
                || tasks.Store.IsBusy
            )
            {
                end.Copy(one);
                return;
            }
            Thread turn = tasks.New(null, null);
            turn.Then = () =>
            {
                // The game may have closed it, or given it up.
                if (part == one && end != null)
                    end.Copy(one);
            };
            tasks.Later(turn);
        }

        void Need(bool reads)
        {
            if (end == null)
                throw new InvalidOperationException("the stream was closed or given away");
            if (end.IsReader != reads)
                throw new InvalidOperationException(reads ? "this end writes" : "this end reads");
            tasks.MustLive();
            if (!tasks.Store.IsBusy)
                tasks.Store.Fuel = tasks.Store.MaxSteps;
        }

        /// <summary>What has come: a list of at most so many values, as byte[] for bytes, or of a future a list with its one value. Null when nothing is there yet.</summary>
        public Array Read(int most)
        {
            Need(true);
            Part done = Look();
            if (done == null && part == null && !IsClosed)
            {
                Copy(new Part { Type = end.Type, Count = end.IsFuture ? 1 : most });
                done = Look();
            }
            if (done == null || done.Done == 0)
                return null;
            return done.Values == null ? new object[done.Done] : done.Got();
        }

        /// <summary>Writes a list of values, or for a future a list with its one value. Not while <see cref="IsBusy"/>: the component takes them when it wants to, and the list must not change before. False when nobody reads any more.</summary>
        public bool Write(Array values)
        {
            Need(false);
            if (IsBusy)
                throw new InvalidOperationException("the component has not taken the last values yet");
            if (IsClosed)
                return false;
            if (end.IsFuture && values.Length != 1)
                Fail.Trap("a future has one value");
            Copy(
                new Part
                {
                    Type = end.Type,
                    Count = values.Length,
                    Values = values,
                }
            );
            Look();
            return !IsClosed;
        }

        /// <summary>Says that nothing more is read or written. A future has to be written before.</summary>
        public void Close()
        {
            if (end == null)
                return;
            if (end.IsBusy)
            {
                end.Cancel();
                Look();
            }
            if (end.IsFuture && !end.IsReader && end.State != EndState.Done)
                throw new InvalidOperationException("a future needs its value before it is closed");
            end.Drop();
            end = null;
            IsClosed = true;
            Leave();
        }

        // To a component.
        internal End Give(CType type, Tasks to)
        {
            if (to != tasks)
                Fail.Trap("a stream or future of another store");
            if (end == null || !end.Is(type, true, tasks) || end.State != EndState.Idle)
                Fail.Trap("not a stream or future of the type that the component wants, or not free");
            End r = end;
            end = null;
            Leave();
            return r;
        }
    }
}
#endif
