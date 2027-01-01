#if WASM_SWITCHING
using System;
using System.Runtime.CompilerServices;

namespace PocketWasm
{
    // The instructions of the stack switching proposal. A call takes no place on the stack of C#, so resume is a call that leaves a mark, its handlers, and suspend copies the registers and the waiting functions up to that mark into an object.
    static partial class Op
    {
        // Those from 0xE0 on, behind the atomic ones.
        public const int ContNew = 0x1D0,
            ContBind = 0x1D1,
            Suspend = 0x1D2,
            Resume = 0x1D3,
            ResumeThrow = 0x1D4,
            ResumeThrowRef = 0x1D5,
            Switch = 0x1D6,
            // Those from Suspend on in the register code: two cells, as Rare.
            Switching = 0xE7;
    }

    static partial class Type
    {
        public const int Cont = 0x68,
            NoCont = 0x75;
    }

    // A continuation: a function that begins, or what stood still, and the values that it has already. Nothing of it when it is consumed.
    sealed class Suspended : Continuation
    {
        public Function First;
        public long[] Values = new long[0];
#if !WASM_NO_SIMD
        public long[] ValuesHigh;
#endif

        // Where the results of its suspend go, from the start on.
        public int To;
    }

    partial class Reader
    {
        // X: the type, Y: the second number, W: where the handlers stand.
        int Switching(int op)
        {
            op += Op.ContNew - 0xE0;
            X = U();
            if (op == Op.ContBind || op == Op.ResumeThrow || op == Op.Switch)
                Y = U();
            if (op < Op.Resume || op > Op.ResumeThrowRef)
                return op;
            W = P;
            for (int i = Count(); i > 0; i--)
            {
                int kind = Byte();
                if (kind > 1)
                    Fail.Malformed("malformed handler");
                U();
                if (kind == 0)
                    U();
            }
            return op;
        }
    }

#if !WASM_NO_VALIDATOR
    partial class Validator
    {
        FuncType Behind(int reference)
        {
            if (reference < 0x200 || (reference & 0xFF) != Type.Cont)
                Fail.Invalid("non-continuation type");
            return m.List.All[(m.List.All[(reference >> 9) - 1].Params[0] >> 9) - 1];
        }

        FuncType TagOf(int i)
        {
            return At(m.Items[4], i, "unknown tag").Function;
        }

        void Fit(int[] t, int from, int[] want)
        {
            if (t.Length - from != want.Length)
                Mismatch();
            Work(want.Length);
            for (int i = 0; i < want.Length; i++)
                if (!Fits(t[from + i], want[i]))
                    Mismatch();
        }

        // Whether the continuation type can stand for a function that takes in from here on and gives results.
        void Stands(int[] takes, int[] gives, FuncType want)
        {
            Fit(want.Params, 0, takes);
            Fit(gives, 0, want.Results);
        }

        int[] Without(int[] t, int count)
        {
            Array.Resize(ref t, count);
            return t;
        }

        void Switching(int op)
        {
            if (op == Op.Suspend)
            {
                FuncType tag = TagOf(X);
                Pop(tag.Params);
                Push(tag.Results);
                return;
            }
            int type = TypeAt(X);
            FuncType f = Behind(type);
            if (op == Op.ContNew)
            {
                Pop(m.List.All[(type >> 9) - 1].Params[0]);
                Push(type | Type.NotNull);
                return;
            }
            Pop(type);
            if (op == Op.ContBind)
            {
                FuncType to = Behind(TypeAt(Y));
                int count = f.Params.Length - to.Params.Length;
                if (count < 0)
                    Mismatch();
                var rest = new int[to.Params.Length];
                Array.Copy(f.Params, count, rest, 0, rest.Length);
                Stands(rest, f.Results, to);
                Pop(Without(f.Params, count));
                Push(TypeAt(Y) | Type.NotNull);
                return;
            }
            if (op == Op.Switch)
            {
                FuncType tag = TagOf(Y);
                if (tag.Params.Length > 0 || f.Params.Length == 0)
                    Mismatch();
                FuncType self = Behind(f.Params[f.Params.Length - 1]);
                Fit(f.Results, 0, tag.Results);
                Fit(tag.Results, 0, self.Results);
                Pop(Without(f.Params, f.Params.Length - 1));
                Push(self.Params);
                return;
            }
            if (op == Op.ResumeThrowRef)
                Pop(Type.Exn);
            else if (op == Op.ResumeThrow && TagOf(Y).Results.Length > 0)
                Mismatch();
            else
                Pop(op == Op.Resume ? f.Params : TagOf(Y).Params);
            int after = P;
            P = (int)W;
            for (int i = Count(); i > 0; i--)
            {
                int kind = Byte();
                FuncType tag = TagOf(U());
                if (kind == 1)
                {
                    if (tag.Params.Length > 0)
                        Mismatch();
                    Fit(tag.Results, 0, f.Results);
                    Fit(f.Results, 0, tag.Results);
                    continue;
                }
                int[] takes = LabelAt(U());
                if (takes.Length != tag.Params.Length + 1)
                    Mismatch();
                Fit(tag.Params, 0, Without(takes, takes.Length - 1));
                Stands(tag.Results, f.Results, Behind(takes[takes.Length - 1]));
            }
            P = after;
            Push(f.Results);
        }
    }
#endif

    partial class Compiler
    {
        FuncType Behind(int type)
        {
            return store.List.All[(home.Types[type].Params[0] >> 9) - 1];
        }

        FuncType TagOf(int i)
        {
            return ((Tag)home.Items[4][i]).Type;
        }

        void Switching(int op)
        {
            if (op == Op.ContNew)
            {
                Give(op, Pop(), 0);
                return;
            }
            FuncType takes = op == Op.Suspend ? TagOf(X) : Behind(X),
                gives = takes;
            int k = takes.Params.Length;
            if (op == Op.ContBind)
            {
                k -= Behind(Y).Params.Length;
                Take(k + 1);
                Give(op, L + n, k);
                return;
            }
            if (op == Op.Switch)
                gives = store.List.All[(store.List.All[(takes.Params[--k] >> 9) - 1].Params[0] >> 9) - 1];
            else if (op == Op.ResumeThrow)
                k = (takes = TagOf(Y)).Params.Length;
            else if (op == Op.ResumeThrowRef)
                k = 1;
#if !WASM_NO_SIMD
            wide |= takes.Wide | gives.Wide;
#endif
            Take(op == Op.Suspend ? k : k + 1);
            int first = regionCount;
            if (op >= Op.Resume && op <= Op.ResumeThrowRef)
                Handlers();
            Emit(op, op == Op.Suspend ? X : Y, L + n, k);
            code[cn - 2] ^= Op.Rare ^ Op.Switching;
            for (; first < regionCount; first++)
                regions[first].From = regions[first].To = cn - 1;
            int[] results =
                op == Op.Suspend || op >= Op.Resume && op <= Op.ResumeThrowRef ? gives.Results : gives.Params;
            Spend(results.Length);
            for (int i = results.Length; i > 0; i--)
                Push(L + n, 0);
        }

        // As the clauses of a block that catches: each becomes a few instructions before, which bring the values to its label.
        void Handlers()
        {
            int after = P,
                over;
            P = (int)W;
            int count = Count();
            if (count > 0)
            {
                store.Room((clauseCount += count) * (long)Region.Bytes);
                over = Leap(Op.Br, 0, 0);
                for (int i = 0; i < count; i++)
                {
                    int kind = Byte();
                    var one = new Region
                    {
                        Handler = kind + 1,
                        Tag = (Tag)home.Items[4][U()],
                        Pc = cn,
                        At = L + n,
                    };
                    if (regionCount == regions.Length)
                        Array.Resize(ref regions, regionCount * 2);
                    regions[regionCount++] = one;
                    if (kind == 1)
                        continue;
                    Label l = labels[ln - 1 - U()];
                    int was = n;
#if !WASM_NO_SIMD
                    wide |= one.Tag.Type.Wide;
#endif
                    int k = one.Tag.Type.Params.Length + 1;
                    Spend(k);
                    for (; k > 0; k--)
                        Push(L + n, 0);
                    Go(l);
                    n = was;
                }
                Patch(ref over);
            }
            P = after;
        }
    }

    partial class Store
    {
        Suspended Known(long reference)
        {
            if ((int)reference == 0)
                Fail.Trap("null continuation reference");
            var c = (Suspended)outside[((int)reference & int.MaxValue) >> 1];
            if (c.First == null && c.Calls == 0)
                Fail.Trap("continuation already consumed");
            return c;
        }

        // Whether a continuation stands in a function of this instance or begins with one: its code has to stay. Also one that nobody has any more, until a collection.
        internal bool Stands(Instance one)
        {
            Spend(outside.Length);
            foreach (object x in outside)
                if (x is Suspended c)
                {
                    if (c.First != null && c.First.Home == one)
                        return true;
                    Spend(c.Calls);
                    for (int i = 0; i < c.Calls; i += 3)
                        if (Functions[c.Frames[i]].Home == one)
                            return true;
                }
            return false;
        }

        void Consume(Suspended c)
        {
            Charge(-c.Bytes);
            c.Bytes = c.Size = c.Calls = 0;
            c.First = null;
            c.Registers = c.High = null;
            c.Values = new long[0];
            c.Frames = null;
        }

        // used: registers above it hold nothing that counts. What c holds has to stand below it.
        int Reference(Suspended c, int used)
        {
            long bytes = 200 + c.Values.Length * 16L;
            if (crowded || !Has(bytes))
                Collect(used);
            int r = Outside(c);
            Charge(bytes, "a continuation");
            Drops(bytes);
            c.Bytes += bytes;
            return r;
        }

        // cont.new and cont.bind. A: the function, or the values, B of them, and the continuation behind them.
        long Make(ref Ins i, int fp, Function f)
        {
            if (i.Op == Op.ContNew)
                return Reference(new Suspended { First = Referred(Stack[fp + i.A], f, 0) }, fp + f.Frame);
            Suspended c = Known(Stack[fp + i.A + i.B]),
                next = (Suspended)c.Clone();
            next.Bytes = 0;
            Append(next, fp + i.A, i.B);
            int r = Reference(next, fp + f.Frame);
            long bytes = c.Bytes;
            Consume(c);
            Charge(bytes);
            next.Bytes += bytes;
            return r;
        }

        void Append(Suspended c, int from, int count)
        {
            int n = c.Values.Length;
            Spend(n + count >> 3);
            Array.Resize(ref c.Values, n + count);
            Array.Copy(Stack, from, c.Values, n, count);
#if !WASM_NO_SIMD
            if (high == null)
                return;
            Array.Resize(ref c.ValuesHigh, n + count);
            Array.Copy(high, from, c.ValuesHigh, n, count);
#endif
        }

        // The values of c and count more behind them go to the register at.
        void Put(Suspended c, int at, int from, int count)
        {
            Append(c, from, count);
            Need(at + c.Values.Length);
            Array.Copy(c.Values, 0, Stack, at, c.Values.Length);
#if !WASM_NO_SIMD
            if (c.ValuesHigh != null)
                Array.Copy(c.ValuesHigh, 0, high, at, c.Values.Length);
#endif
        }

        // The function of the frame at depth calls it from the register at on, with count values more. Gives the function that begins, or null.
        Function GoOn(Suspended c, int at, int from, int count)
        {
            Function first = c.First;
            if (first == null)
            {
                Append(c, from, count);
                GoOn(c, at);
                Put(c, at + c.To, 0, 0);
            }
            else
            {
                Put(c, entry = at, from, count);
                // As in Turn.
                clean = Ints.Min(clean, at);
            }
            Consume(c);
            return first;
        }

        // The nearest waiting function that has a handler of this kind for the tag.
        Region Handler(int kind, Tag tag, int bottom, out int d)
        {
            for (d = depth - 1; d >= bottom; d--)
            {
                Region[] regions = Functions[frames[d * 3]].Regions;
                int at = frames[d * 3 + 1] - 1;
                Spend(regions.Length + 1);
                foreach (Region one in regions)
                    if (one.From == at && one.Handler == kind && one.Tag == tag)
                        return one;
            }
            Fail.Trap("unhandled tag");
            return null;
        }

        // What runs above the frame d becomes a continuation, whose results go to the register to.
        int Suspend(int d, int to, int end)
        {
            var c = new Suspended { To = to - frames[d * 3 + 5] };
            if (!Has((end + depth) * 16L))
                Collect(end);
            Cut(c, d, frames[d * 3 + 5], end);
            return Reference(c, end);
        }

        // Where a function begins that Switching gave.
        int entry;

        // Gives the function that begins at entry, or null when the one at depth goes on. For resume the caller calls it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        Function Switching(Function f, int pc, int fp, int bottom)
        {
            Ins i = Cell.Read(f.Code, pc - 1);
            At(f, pc);
            int at = fp + i.A,
                k = i.B,
                end = fp + f.Frame,
                r = depth * 3,
                d;
            frames[r] = f.Address;
            frames[r + 1] = pc;
            frames[r + 2] = fp;
            Spend(20);
            Tag tag = i.Op == Op.ResumeThrowRef || i.Op == Op.Resume ? null : (Tag)f.Home.Items[4][i.D];
            if (i.Op == Op.Suspend)
            {
                Region one = Handler(1, tag, bottom, out d);
                int c = Suspend(d, at, end),
                    to = frames[d * 3 + 2] + one.At;
                Array.Copy(Stack, at, Stack, to, k);
#if !WASM_NO_SIMD
                if (high != null)
                    Array.Copy(high, at, high, to, k);
#endif
                Stack[to + k] = c;
                frames[d * 3 + 1] = one.Pc;
                depth = d;
                return null;
            }
            Suspended other = Known(Stack[at + k]);
            if (i.Op == Op.Switch)
            {
                Handler(2, tag, bottom, out d);
                int start = frames[d * 3 + 5];
                Stack[at + k] = Suspend(d, at, end);
                depth = d;
                Function first = GoOn(other, start, at, k + 1);
                if (first != null)
                    depth++;
                return first;
            }
            if (i.Op == Op.Resume)
                return GoOn(other, at, at, k);
            // Throw looks only at the registers of its values.
            if (crowded)
                Collect(end);
            Thrown x = tag == null ? Again((int)Stack[at]) : Throw(tag, at);
            // One that did not begin throws at the resume.
            if (other.First == null)
                GoOn(other, at);
            Consume(other);
            Unwind(x, bottom);
            return null;
        }
    }
}
#endif
