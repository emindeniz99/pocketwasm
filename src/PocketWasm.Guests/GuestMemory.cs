#if WASM_GUESTS && !WASM_NO_GUEST_PLUGINS
using System;
using System.Collections.Generic;
using System.Text;
// The Component Model has a class Task of its own in this namespace.
using AnyTask = System.Threading.Tasks.Task;

namespace PocketWasm.Generated
{
    /// <summary>The members of a class for compiled guests, by their number.</summary>
    public delegate long GuestCode(int member, Call c, GuestMemory m);

    /// <summary>What a member does when its task has ended.</summary>
    public delegate long GuestEnd(GuestMemory m, AnyTask t, int to);

    /// <summary>Values in the memory of a compiled guest, laid out as the canonical ABI of the Component Model says. Every place and length is the guest's word, so each is checked.</summary>
    public sealed class GuestMemory
    {
        readonly GuestHost host;
        Instance caller;
        Memory memory;
        Function realloc;

        // While the guest makes room for a value it may not call back, as the standard says. Otherwise it could begin the next call in each one.
        bool makesRoom;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !UNITY_5_3_OR_NEWER
        // The member that runs, for the warning about objects that nobody closes.
        string runs;
#endif

        long taken;
        readonly long[] four = new long[4],
            one = new long[1];
        byte[] letters = new byte[256];

        // The objects that the guest holds, each at the place that the end of its number says, and these numbers. More than half of the places are free.
        object[] objects = new object[16];
        int[] numbers = new int[16];
        int count;

        // Which number an object has, so that the guest gets the same one again. A boss that a plugin reads in each frame is one object then, whoever forgets to let go of it.
        readonly Dictionary<object, int> places = new Dictionary<object, int>(new GuestHost.Same());

        // How often the guest got the object at each place and has not let go of it.
        int[] times = new int[16];

        public GuestMemory(GuestHost host)
        {
            this.host = host;
        }

        static void Second()
        {
            Fail.State(
                "this GuestHost has a plugin already, whose objects another one could reach; make a new GuestHost for each instance"
            );
        }

        static WasmTrap Trap(string message)
        {
            return new WasmTrap(TrapKind.Trap, message);
        }

        /// <summary>Adds a function for each line of the list: a name, a blank, and the registers. For the methods of an object type is its name for guests, else null.</summary>
        public void Add(Imports imports, string at, string type, string list, GuestCode code)
        {
            if (caller != null)
                Second();
            string start = type == null ? "" : "[method]" + type + ".";
            string[] lines = list.Split('\n');
            for (int i = 0; i < lines.Length && list != ""; i++)
            {
                int member = i,
                    blank = lines[i].IndexOf(' ');
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !UNITY_5_3_OR_NEWER
                string name = (type ?? at.Substring(at.IndexOf('/') + 1)) + "." + lines[i].Substring(0, blank);
#endif
                imports.Add(at, start + lines[i].Substring(0, blank), lines[i].Substring(blank + 1), c =>
                {
                    Enter(c);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !UNITY_5_3_OR_NEWER
                    runs = name;
#endif
                    return code(member, c, this);
                });
            }
            if (type != null)
                imports.Add(at, "[resource-drop]" + type, "i:", c => code(-1, c, this));
        }

        /// <summary>Says what the structs and enums of an interface are, so that a plugin with others does not start: GuestShapes.</summary>
        public static void Know(Imports imports, string at, string types)
        {
            imports.Looks += module => GuestShapes.Check(module, at, types, imports);
        }

        /// <summary>A guest called: from now on this is about its memory.</summary>
        void Enter(Call c)
        {
            if (makesRoom)
                throw Trap("a guest cannot call the game while it makes room for a value");
            taken = 0;
            Use(c.Caller);
        }

        /// <summary>C# calls the guest: from now on this is about its memory.</summary>
        internal void Enter(Instance guest)
        {
            if (makesRoom)
                throw Trap("a guest cannot be called while it makes room for a value");
            taken = 0;
            Use(guest);
        }

        // A guest that does not run has no fuel to give: an answer that comes later, or a call of the game that begins or has ended.
        void Spend(long steps)
        {
            if (caller.Store.IsBusy)
                caller.Store.Spend(steps);
        }

        void Use(Instance instance)
        {
            if (instance == null || instance.Memory == null)
                throw Trap("only a module with a memory can call this function");
#if !WASM_NO_JOIN
            // What a guest joined to itself is a part of it, and can go. With another memory the places that it names would be somewhere else.
            if (instance.Maker.Memory != instance.Memory)
                throw Trap("a joined module can call this function only with the memory of its maker");
            instance = instance.Maker;
#endif
            if (instance == caller)
                return;
            if (caller != null)
                Second();
            caller = instance;
            memory = instance.Memory;
            realloc = null;
            instance.Store.KnowStack(instance);
        }

        // ---- what the guest gives

        // The guest chooses how much C# has to make, and many lists can lie in the same place.
        void Take(int count, int size)
        {
            long bytes = (long)(uint)count * size;
            if ((taken += bytes) > host.MaxBytes)
                Fail.Limit("the arguments of one call take more than " + host.MaxBytes + " bytes");
            Spend(bytes >> 2);
        }

        /// <summary>Looks whether a list of the guest can be there. size: of an element in its memory, inCSharp: about what one takes here.</summary>
        public void List(int at, int count, int size, int inCSharp)
        {
            if ((uint)at + (long)(uint)count * size > memory.Size)
                throw Trap("a list of the guest is not in its memory");
            Take(count, inCSharp);
        }

        public byte Byte(int at)
        {
            return memory[at];
        }

        public int Short(int at)
        {
            return memory[at] | memory[at + 1] << 8;
        }

        public int Int(int at)
        {
            return memory.ReadInt(at);
        }

        public long Long(int at)
        {
            return (uint)memory.ReadInt(at) | (long)memory.ReadInt(at + 4) << 32;
        }

        public string Text(int at, int length)
        {
            Take(length, 2);
            return memory.Text(at, length);
        }

        public byte[] Bytes(int at, int length)
        {
            Take(length, 1);
            return memory.Read(at, length).ToArray();
        }

        /// <summary>The number of a case, when there are so many.</summary>
        public int Which(int v, int count)
        {
            if ((uint)v >= (uint)count)
                throw Trap("a value of the guest has no such case");
            return v;
        }

        internal int Objects
        {
            get { return count; }
        }

        // The place of the object with this number, or -1. No number comes a second time, so one from before means nobody and never another object.
        int Place(int number)
        {
            int at = number & objects.Length - 1;
            return numbers[at] == number && objects[at] != null ? at : -1;
        }

        // The guest lets go of an object once. When it got it no other time, the object is no longer the guest's.
        object Release(int number)
        {
            int at = Place(number);
            if (at < 0)
                return null;
            object o = objects[at];
            if (times[at] == int.MaxValue || --times[at] > 0)
                return o;
            places.Remove(o);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !UNITY_5_3_OR_NEWER
            from.Remove(number);
#endif
            objects[at] = null;
            count--;
            return o;
        }

        /// <summary>The guest lets go of an object. isOne: whether it is of the type that the guest says.</summary>
        public long Drop(int number, bool isOne)
        {
            if (!isOne || Release(number) == null)
                throw Wrong("object");
            return 0;
        }

        /// <summary>The object with this number. Generated code looks at its type.</summary>
        public object Object(int number)
        {
            int at = Place(number);
            return at < 0 ? null : objects[at];
        }

        /// <summary>The object with this number, which the guest gives away in a record: the number is free then.</summary>
        public object Taken(int number)
        {
            return Release(number);
        }

        /// <summary>Whether this is a trap of the guest itself, which ends it. One of another module that the game used, in the same store too, is an error like others.</summary>
        public bool IsOwn(Exception e)
        {
#if WASM_NO_TRACES
            return e is WasmTrap;
#else
            Instance last = e is WasmTrap trap ? trap.Way?.Outermost : null;
            return e is WasmTrap && (last == null || last == caller);
#endif
        }

        /// <summary>Ends the call when an object is not there, or is of another type.</summary>
        public WasmTrap Wrong(string type)
        {
            return Trap("the guest holds no " + type + " with this number");
        }

        // ---- what the guest gets

        /// <summary>Room that the guest makes for a value.</summary>
        public int Room(int count, int size, int align)
        {
            if (count == 0)
                return align;
            if (realloc == null)
            {
                // A plugin may have a quicker one for a game that reads its room at once, as guest.kt has.
                realloc = (caller.Export("guest_realloc") ?? caller.Export("cabi_realloc")) as Function;
                if (realloc == null || realloc.Signature != "iiii:i")
                {
                    realloc = null;
                    Fail.Unlinkable("the guest exports no cabi_realloc, so it cannot get a text or a list");
                }
            }
            four[2] = align;
            four[3] = checked(count * size);
            Spend(four[3] >> 2);
            makesRoom = true;
            try
            {
                realloc.Call(four, one);
            }
            finally
            {
                makesRoom = false;
            }
            return (int)one[0];
        }

        public void PutByte(int at, int v)
        {
            memory[at] = (byte)v;
        }

        public void PutShort(int at, int v)
        {
            memory[at] = (byte)v;
            memory[at + 1] = (byte)(v >> 8);
        }

        public void PutInt(int at, int v)
        {
            memory.WriteInt(at, v);
        }

        public void PutLong(int at, long v)
        {
            memory.WriteInt(at, (int)v);
            memory.WriteInt(at + 4, (int)(v >> 32));
        }

        public void PutPair(int at, int to, int count)
        {
            memory.WriteInt(at, to);
            memory.WriteInt(at + 4, count);
        }

        /// <summary>Writes the place and the length of a text there.</summary>
        public void PutText(int at, string text)
        {
            int to = Copy(text, out int length);
            PutPair(at, to, length);
        }

        public void PutBytes(int at, byte[] bytes)
        {
            PutPair(at, Copy(bytes), bytes.Length);
        }

        /// <summary>The same for two registers of a call.</summary>
        public void SetText(long[] a, int i, string text)
        {
            a[i] = Copy(text, out int length);
            a[i + 1] = length;
        }

        public void SetBytes(long[] a, int i, byte[] bytes)
        {
            a[i] = Copy(bytes);
            a[i + 1] = bytes.Length;
        }

        int Copy(string text, out int length)
        {
            length = Encoding.UTF8.GetByteCount(NotNull(text, "a string"));
            if (length > letters.Length)
                letters = new byte[Ints.Max(length, 1024)];
            Encoding.UTF8.GetBytes(text, 0, text.Length, letters, 0);
            int to = Room(length, 1, 1);
            memory.Write(to, new ReadOnlySpan<byte>(letters, 0, length));
            if (length > 1 << 16)
                letters = new byte[256];
            return to;
        }

        int Copy(byte[] bytes)
        {
            int to = Room(NotNull(bytes, "an array").Length, 1, 1);
            memory.Write(to, bytes);
            return to;
        }

        /// <summary>What has to be there. A compiled guest has no null, unless the type says so.</summary>
        public static T NotNull<T>(T value, string what)
            where T : class
        {
            return value
                ?? throw new InvalidOperationException(
                    what + " for a guest is null; a type with ? may be, where the file has #nullable enable"
                );
        }

        /// <summary>A number for the object, which the guest holds until it drops it as often as it got it.</summary>
        public int Keep(object o, string what)
        {
            NotNull(o, what);
            if (places.TryGetValue(o, out int number))
            {
                int at = number & objects.Length - 1;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !UNITY_5_3_OR_NEWER
                if (!isWarned)
                    from[number] = runs;
#endif
                // So many that it stays for ever.
                if (times[at] != int.MaxValue)
                    times[at]++;
            }
            else
            {
                if (count >= host.MaxObjects)
                    Fail.Limit("the guest holds " + host.MaxObjects + " objects and lets none go");
                if ((count + 1) * 2 > objects.Length)
                    Grow();
                // Behind the last one that this guest got, also before it was saved. The places in use are fewer than the free ones, so this looks at two for each object, all in all.
                do number = caller.Given = caller.Given == int.MaxValue ? 1 : caller.Given + 1;
                while (objects[number & objects.Length - 1] != null);
                // First what can find no memory: the guest does not hold what it never got.
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !UNITY_5_3_OR_NEWER
                if (!isWarned)
                    from[number] = runs;
#endif
                places.Add(o, number);
                objects[number & objects.Length - 1] = o;
                numbers[number & objects.Length - 1] = number;
                times[number & objects.Length - 1] = 1;
                count++;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !UNITY_5_3_OR_NEWER
            Note();
#endif
            return number;
        }

        /// <summary>Generated code gives Unity's Console, which this assembly does not know.</summary>
        public void Warns(Action<string> console)
        {
            host.Warned = host.Warned ?? console;
        }

        void Grow()
        {
            object[] were = objects;
            int[] had = numbers,
                often = times;
            // All three or none: the device can have no memory for the last one.
            var more = new object[were.Length * 2];
            var others = new int[were.Length * 2];
            times = new int[were.Length * 2];
            objects = more;
            numbers = others;
            for (int i = 0; i < were.Length; i++)
            {
                int at = had[i] & objects.Length - 1;
                if (were[i] == null)
                    continue;
                objects[at] = were[i];
                numbers[at] = had[i];
                times[at] = often[i];
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || !UNITY_5_3_OR_NEWER
        // Which member gave the object of each number.
        readonly Dictionary<int, string> from = new Dictionary<int, string>();
        bool isWarned;

        void Note()
        {
            if (isWarned)
                return;
            if (count < Ints.Max(100, host.MaxObjects / 10))
                return;
            isWarned = true;
            var counts = new Dictionary<string, int>();
            string most = runs,
                kind = "";
            for (int i = 0; i < objects.Length; i++)
                if (objects[i] != null)
                {
                    string member = from[numbers[i]];
                    counts.TryGetValue(member, out int n);
                    counts[member] = n + 1;
                    if (n >= (counts.TryGetValue(most, out int best) ? best : 0))
                        most = member;
                }
            for (int i = 0; i < objects.Length; i++)
                if (objects[i] != null && from[numbers[i]] == most)
                    kind = objects[i].GetType().Name;
            from.Clear();
            string text =
                "PocketWasm: a plugin holds "
                + count
                + " objects of the game, and "
                + counts[most]
                + " of them are "
                + kind
                + " out of "
                + most
                + ". Close each one that it does not need any more, or the plugin ends at "
                + host.MaxObjects;
            if (host.Warned != null)
                host.Warned(text);
#if !UNITY_5_3_OR_NEWER
            else
                Console.Error.WriteLine(text);
#endif
        }
#endif

        /// <summary>Writes a message where a result has its error. offset: from the result to its value.</summary>
        public long Failed(int at, int offset, Exception e)
        {
            // What .NET takes for an exception. Otherwise a plugin that provokes them has many times the time that its fuel says.
            Spend(5000);
            PutByte(at, 1);
            PutText(at + offset, e.Message);
            return 0;
        }

        /// <summary>Gives what a task ends with, by the function end. When it has not ended, the module waits, which only a call of Begin can. to: where the result goes. gives: whether it is the result itself.</summary>
        public long Later(Call c, AnyTask task, GuestEnd end, int to, bool gives)
        {
            if (NotNull(task, "a Task").IsCompleted)
                return end(this, task, to);
#if !WASM_NO_PAUSE
            Pending pending = c.Later();
            Instance instance = c.Caller;
            Execution run = instance.Store.Running;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !UNITY_5_3_OR_NEWER
            string name = runs;
#endif
            host.Wait(run, task, t =>
            {
                Use(instance);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || !UNITY_5_3_OR_NEWER
                runs = name;
#endif
                long r;
                try
                {
                    r = end(this, t, to);
                }
                catch
                {
                    // The game hears of it here. The call of the guest would wait for ever.
                    run.Stop();
                    throw;
                }
                pending.Done(gives ? new[] { r } : new long[0]);
            });
            return 0;
#else
            throw Trap("the answer comes later, and this build has WASM_NO_PAUSE");
#endif
        }
    }
}

namespace PocketWasm
{
    partial class Store
    {
        // The stack that a compiler keeps in the memory of a module, and where it stands while no call is open. A call that ends by an exception or by Stop leaves it where it was, so some thousand of them would use it up.
        Global[] guestStacks = new Global[0];
        long[] guestRests = new long[0];

        internal void KnowStack(Instance guest)
        {
            var one = guest.Export("__stack_pointer") as Global;
            int place = one == null ? -1 : Array.IndexOf(guest.Items[(int)ExternKind.Global], one);
            Module m = guest.Module;
            if (place < m.Imported[(int)ExternKind.Global] || !one.Mutable || Array.IndexOf(guestStacks, one) >= 0)
                return;
            int n = guestStacks.Length;
            // The list that others go through grows last.
            Array.Resize(ref guestRests, n + 1);
            guestRests[n] = m.Constant(
                new Reader(m.Bytes, m.Items[(int)ExternKind.Global][place].At, m.Bytes.Length),
                guest
            );
            Array.Resize(ref guestStacks, n + 1);
            guestStacks[n] = one;
        }

        static string Said(Memory memory, int at)
        {
            int length = memory.ReadInt(at + 4);
            return "uncaught exception"
                + (length > 0 && length <= 1 << 16 ? ": " + memory.Text(memory.ReadInt(at), length) : "");
        }

        // A module of tools/lower caught its exception once more itself, and gives the place of the words.
        internal static long Told(Call c)
        {
            throw new WasmTrap(TrapKind.Exception, Said(c.Memory, c.Int(0)));
        }

#if !WASM_NO_EXCEPTIONS
        // The exception whose words the module says now.
        Thrown told;

        // Only the language knows what is in an exception of its own. So its function guest_words calls C#, which throws this one again, catches it there as its own, and gives the place of the text.
        partial void Words(Thrown x, Instance home, int at, ref string message)
        {
            if (
                told != null
                || home.Memory == null
                || !(home.Export("guest_words") is Function words)
                || words.Signature != ":i"
            )
                return;
            // The call that ends here puts it back.
            top = at;
            told = x;
            try
            {
                message = Said(home.Memory, (int)words.Call());
            }
            catch (Exception)
            {
                // Then it stays without words, also when the function called a method of the game that threw.
            }
            told = null;
        }

        internal static long Again(Call c)
        {
            Thrown x = c.Caller?.Store.told;
            if (x == null)
                throw new WasmTrap(TrapKind.Trap, "guest.again is for guest_words alone");
            throw new WasmTrap(TrapKind.Exception, "again") { Thrown = x };
        }
#endif

        partial void AtRest()
        {
#if !WASM_NO_PAUSE
            if (standing != null)
                return;
#endif
            for (int i = 0; i < guestStacks.Length && nesting == 0; i++)
                Globals[guestStacks[i].Address] = guestRests[i];
        }

#if !WASM_NO_PAUSE
        // The call that runs now and can wait.
        internal Execution Running
        {
            get { return running; }
        }
#endif
    }
}
#endif
