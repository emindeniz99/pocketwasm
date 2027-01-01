#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Text;
using PocketWasm.Generated;
// The Component Model has a class Task of its own in this namespace.
using AnyTask = System.Threading.Tasks.Task;

namespace PocketWasm
{
    /// <summary>A script threw an error that it does not catch, or it was stopped at a limit. <see cref="Exception.InnerException"/> is the exception of C# or the trap that caused it.</summary>
    public sealed class ScriptError : Exception
    {
        /// <summary>Where in the script, as the engine prints its calls. Can be empty.</summary>
        public readonly string Calls;

        public ScriptError(string message, string calls = "", Exception inner = null)
            : base(message, inner)
        {
            Calls = calls;
        }
    }

    /// <summary>
    /// Scripts in an engine that comes as WebAssembly: QuickJS, Lua, or another one that has the functions of plugins/guests/guest.h. C# is the same for all.
    /// <para><see cref="Add"/> what scripts may use, make the instance with the imports of <see cref="AddTo"/>, then <see cref="Start"/>. In each frame call <see cref="GuestHost.Update"/>.</para>
    /// </summary>
    public sealed class ScriptHost : GuestHost
    {
        readonly List<IGuest> roots = new List<IGuest>();

        /// <summary>The most answers that scripts may wait for at a time. One question more is an error for the script, and the game does not hear of it.</summary>
        public int MaxQuestions = 10000;

        /// <summary>How often a script and the game may call each other inside of each other: a script calls a method, which calls a function of the script, and so on. One time more is an error that the script can catch, and the engine goes on. <see cref="Limits.Nesting"/> comes later and ends the engine, and on a cheap Android phone that took 5.7 seconds.</summary>
        public int MaxNested = 30;

        /// <summary>What random numbers of Lua and Python begin with. Set it before <see cref="Start"/>, and a script with the same Seed, <see cref="Clock"/>, calls and answers does the same again, on a server too. Without it, others each time.</summary>
        public int? Seed;

        /// <summary>The time for scripts, in milliseconds since 1970. JavaScript's random numbers begin with it. Without it, the clock of the device.</summary>
        public Func<double> Clock;
        int drawn;

        // The number of a type for the engine is its place here.
        readonly List<GuestType> types = new List<GuestType>();

        // The number of an object for the engine is its place here. 0 is nobody. Free places serve again, for the engine has a row of these numbers too.
        object[] objects = new object[16];
        int[] free = new int[16];
        int used = 1,
            freeCount;

        // Which number an object has, so that a script gets the same one again.
        readonly Dictionary<object, int> places = new Dictionary<object, int>(new Same());

        // How often the engine got the object of each number and has not let go of it.
        int[] times = new int[16];
        readonly Packed packed;
        Instance engine;
        Function room,
            run,
            call,
            done,
            collect;
        readonly long[] two = new long[2],
            three = new long[3],
            one = new long[1];
        int depth,
            nextTask,
            turns;
        bool isStopped,
            collects;
        Exception last;

        // The engine was stopped in the middle of its work: each call that is open has to end.
        WasmTrap broken;

        // An exception of the game's Printed or Failed. It waits until the engine is at rest.
        Exception late;

        // The values that "answer" gives: packed, except while the engine collects.
        Packed answering;
        Instance.Moment state;
        object[] objectsThen;
        int[] timesThen,
            freeThen;
        int usedThen,
            freeCountThen;
        object waitingThen;

        // A script got the error for an answer that it had before a stop. The next stop must not take the engine back in front of that.
        bool isOutdated;

        public ScriptHost()
        {
            answering = packed = new Packed(this);
        }

        /// <summary>A line that a script prints: console.log in JavaScript, print in Lua.</summary>
        public event Action<string> Printed;

        /// <summary>An error that no call of C# can throw: in a script that went on after an answer came, or in a promise that nobody looks at.</summary>
        public event Action<ScriptError> Failed;

        /// <summary>Gives scripts an object of a class with [Guest("name")] under this name. Before <see cref="Start"/>.</summary>
        public ScriptHost Add(object root)
        {
            var guest = root as IGuest;
            if (guest == null || guest.Type.Root == null)
                Fail.Argument("scripts begin with an object of a class with [Guest(\"name\")]");
            if (engine != null)
                Fail.State("give it before the engine starts");
            for (int i = 0; i < roots.Count; i++)
                if (roots[i].Type.Root == guest.Type.Root)
                    Fail.Argument("scripts have " + guest.Type.Root + " already");
            roots.Add(guest);
            Know(guest.Type);
            // The first numbers belong to these, so they are the same after a saved start.
            places.Add(guest, Keep(guest));
            return this;
        }

        /// <inheritdoc/>
        public override int Objects
        {
            get { return used - 1 - freeCount; }
        }

        int Keep(object o)
        {
            int at;
            if (freeCount > 0)
                at = free[--freeCount];
            else
            {
                if (used == objects.Length)
                    Array.Resize(ref objects, used * 2);
                at = used++;
            }
            objects[at] = o;
            return at;
        }

        /// <summary>The type of an object that scripts hold, by its number in "guest.call", or null. For who writes down what they call.</summary>
        public GuestType TypeOf(int number)
        {
            return (Find(number) as IGuest)?.Type;
        }

        // The object, or null when the engine does not hold one of this number.
        internal object Find(int number)
        {
            return (uint)number < (uint)used ? objects[number] : null;
        }

        void Know(GuestType type)
        {
            if (types.Contains(type))
                return;
            types.Add(type);
            foreach (GuestType other in type.Uses())
                Know(other);
        }

        internal int NumberOf(GuestType type)
        {
            // An object of a class that another assembly made is one of its base class for scripts.
            for (GuestType t = type; t != null; t = t.Base)
            for (int i = 0; i < types.Count; i++)
                if (types[i] == t)
                    return i;
            throw new InvalidOperationException(
                "scripts do not know "
                    + type.Text.Split('\n')[0].Substring(2)
                    + ": no member that they can use names this type"
            );
        }

        // The number of an object that goes to the engine now.
        internal int Send(IGuest o)
        {
            if (!places.TryGetValue(o, out int number))
            {
                // A function of the collector can run then, and get this very object.
                if (Objects >= Places)
                    Full();
                if (!places.TryGetValue(o, out number))
                    places.Add(o, number = Keep(o));
            }
            if (number >= times.Length)
                Array.Resize(ref times, number * 2);
            // So many that it stays for ever.
            if (times[number] != int.MaxValue)
                times[number]++;
            return number;
        }

        // The engine lets go of an object that it got so many times. One that is on its way to it stays.
        internal void Drop(int number, int count)
        {
            if (count <= 0 || number <= roots.Count || !(Find(number) is object o))
                return;
            if (times[number] != int.MaxValue && (times[number] -= count) <= 0)
            {
                places.Remove(o);
                times[number] = 0;
                objects[number] = null;
                if (freeCount == free.Length)
                    Array.Resize(ref free, freeCount * 2);
                free[freeCount++] = number;
            }
        }

        // Some that scripts forgot may stand beside the most that they hold. Otherwise each few new ones would cost a look through the whole engine.
        int Places
        {
            get { return MaxObjects + MaxObjects / 4; }
        }

        void Full()
        {
            // The engine may not know yet that scripts forgot some.
            if (collect != null)
                Frees();
            // Also in a call of the game, which gives one more: it is the scripts that keep them.
            if (Objects >= MaxObjects)
                throw new ScriptError("scripts hold " + MaxObjects + " objects of the game and let none go");
        }

        void Frees()
        {
            if (collects)
                return;
            collects = true;
            turns++;
            try
            {
                collect.Call();
            }
            catch (WasmTrap e)
            {
                broken = e;
                throw;
            }
            finally
            {
                collects = false;
                answering = packed;
            }
        }

        /// <summary>Frees all that scripts have forgotten, now. The engine does it by itself too, at a moment that nobody chose: JavaScript all at once, which takes longer than a frame when scripts hold tables with thousands of rows. Call it where no player sees it, such as behind a loading screen.</summary>
        /// <exception cref="ScriptError">It took more steps than a call may take.</exception>
        public void Collect()
        {
            Ready();
            Begin();
            try
            {
                Frees();
                Rested();
            }
            catch (WasmTrap e)
            {
                throw Stopped(e);
            }
            finally
            {
                End();
            }
        }

        // The name says the form of the bridge. When a byte of it means something else, this becomes guest-2, and an engine of before is refused at its start: tools/forms.py.
        const string Bridge = "guest";

        /// <summary>Adds the functions that an engine needs. One of a later day can ask for more: it starts all the same, and each function that is not here answers with <see cref="Imports.NotThere"/>.</summary>
        public Imports AddTo(Imports imports)
        {
            return imports
                .AddUnknown(Bridge)
                .Add(Bridge, "call", "iiiii:i", Called)
                .Add(Bridge, "answer", "i:", c =>
                {
                    c.Memory.Write(c.Int(0), new ReadOnlySpan<byte>(answering.Goes, 0, answering.Length));
                    answering.Clear();
                    return 0;
                })
                .Add(Bridge, "drop", "ii:", c =>
                {
                    Drop(c.Int(0), c.Int(1));
                    return 0;
                })
                // A script gave up a question.
                .Add(Bridge, "leave", "i:", c =>
                {
                    c.Spend(Leave(c.Int(0)));
                    return 0;
                })
                .Add(Bridge, "failed", "ii:", c =>
                {
                    Tell(null, Error(c.Text(0)));
                    return 0;
                })
                // Four random bytes. Lua's and Python's random numbers begin with them.
                .Add(Bridge, "seed", ":i", c => Seed == null ? Guid.NewGuid().GetHashCode() : Draw((uint)Seed.Value))
                .Add(Bridge, "time", "i:l", c =>
                    Clock != null ? Nanoseconds(Clock())
                    : c.Int(0) == 0 ? (DateTime.UtcNow.Ticks - 621355968000000000) * 100
                    : (long)(Stopwatch.GetTimestamp() * (1000000000.0 / Stopwatch.Frequency))
                )
                .Add(Bridge, "print", "ii:", c =>
                {
                    Tell(c.Text(0), null);
                    return 0;
                });
        }

        // Those since 1970 are more than a double holds, and a third of all milliseconds became the one before. So the whole ones alone.
        static long Nanoseconds(double milliseconds)
        {
            long whole = (long)milliseconds;
            return whole * 1000000 + (long)((milliseconds - whole) * 1000000);
        }

        // Python asks for its random bytes four at a time, so each time gives others: splitmix32.
        long Draw(uint x)
        {
            x += (uint)++drawn * 0x9E3779B9;
            x = (x ^ x >> 16) * 0x21F0AAAD;
            x = (x ^ x >> 15) * 0x735A2D97;
            return (int)(x ^ x >> 15);
        }

        // The trap that ends the calls below. Without a call of this class nobody would take note that it was thrown.
        WasmTrap Broke()
        {
            WasmTrap e = broken;
            if (depth == 0)
                broken = null;
            return e;
        }

        internal WasmTrap Break(string message)
        {
            return broken = new WasmTrap(TrapKind.Trap, message);
        }

        // A line or an error, for who listens. An exception must not go through the engine, which would stay in the middle of its work.
        void Tell(string line, ScriptError error)
        {
            try
            {
                if (error == null)
                    Printed?.Invoke(line);
                else if (Failed == null)
                    throw error;
                else
                    Failed(error);
            }
            catch (Exception e)
            {
                late = late ?? e;
            }
            if (broken != null)
                throw Broke();
        }

        // A script uses a member: the object, the member, the arguments, where the answer goes and how much fits there. Gives the length of the answer, or below zero when nothing was written and the engine has to fetch it with "answer".
        long Called(Call c)
        {
            // A script can have a function that runs when its table is collected. A value for the engine is half written then.
            Packed p = answering = collects ? new Packed(this) : packed;
            int length = c.Int(3);
            c.Spend(20 + ((uint)length >> 2));
            if ((uint)length > (uint)MaxBytes)
                Fail.Limit("the arguments take more than " + MaxBytes + " bytes");
            // What an engine did not fetch.
            p.Discard();
            p.Load(c.Memory.Read(c.Int(2), length));
            int turn = turns;
            var o = Find(c.Int(0)) as IGuest;
            try
            {
                if (o == null)
                    Fail.State("the game has let go of this object");
                if (Questions >= MaxQuestions && Line(o.Type, c.Int(1))[0] == 'a')
                    Fail.State("scripts wait for " + MaxQuestions + " answers of the game already");
                o.Call(c.Int(1), p);
            }
            catch (Exception e)
            {
                // The trap of another module, which this method uses, is an error like others.
                last = e;
                // What .NET takes for an exception.
                c.Spend(5000);
                if (broken == null)
                    p.Fail(e, Packed.IsWrong(e) ? Line(o.Type, c.Int(1)).Substring(2) + ": " : "");
            }
            if (broken != null)
                throw Broke();
            int size = p.Length;
            c.Spend(size >> 2);
            // When C# called the engine meanwhile, the place may belong to something else by now.
            if (size > c.Int(4) || turn != turns)
                return -size;
            c.Memory.Write(c.Int(2), new ReadOnlySpan<byte>(p.Goes, 0, size));
            p.Clear();
            return size;
        }

        // Such as "m heal", or an "a" in front when the answer comes later.
        static string Line(GuestType type, int member)
        {
            string[] lines = type.Text.Split('\n');
            return (uint)member < (uint)(lines.Length - 1) ? lines[member + 1] : "  ";
        }

        /// <summary>What <see cref="Start"/> tells the engine: a sum in four bytes, then all types and members as text. tools/started takes it as a file and does the start on your computer; the game then begins with <see cref="StartRestored"/>.</summary>
        public byte[] Beginning()
        {
            var text = new StringBuilder("    ");
            for (int i = 0; i < types.Count; i++)
                text.Append(types[i].Text).Append('\n');
            for (int i = 0; i < roots.Count; i++)
            {
                GuestType type = roots[i].Type;
                text.Append("o ").Append(type.Root).Append(' ').Append(types.IndexOf(type)).Append('\n');
            }
            byte[] bytes = Encoding.UTF8.GetBytes(text.ToString());
            // FNV-1a. A saved state has it, so that the next version of the game knows whether its members still have the same numbers.
            uint sum = 2166136261;
            for (int i = 4; i < bytes.Length; i++)
                sum = unchecked((sum ^ bytes[i]) * 16777619);
            for (int i = 0; i < 4; i++)
                bytes[i] = (byte)(sum >> i * 8);
            return bytes;
        }

        /// <summary>Starts the engine in a new instance and tells it what was given. When the module has a function _initialize, call that before.
        /// <para>An engine that has started already, in a file of tools/started, goes on from there, as with <see cref="StartRestored"/>.</para></summary>
        /// <exception cref="WasmTrap">The file is no script engine, it has too little memory or steps, or it was started for another version of the game.</exception>
        public void Start(Instance instance)
        {
            Take(instance);
            if (HasStarted())
                return;
            Function start = Of(instance, "guest_start", "iii:i");
            // Until it has started: an engine that was stopped in its start runs no script.
            isStopped = true;
            Begin();
            try
            {
                Begins();
                Began(start.Call(three));
            }
            finally
            {
                End();
            }
        }

        // Whether the engine comes from tools/started or from a state. A new one has no place for bytes yet, for nobody ever gave it some, and only then its other functions may be called.
        bool HasStarted()
        {
            one[0] = 0;
            try
            {
                if (room.Call(one) == 0)
                    return false;
            }
            catch
            {
                // Nothing in it has started, so no script may go there.
                Leave();
                throw;
            }
            int sum = Forget();
            if (sum != 0)
                Fits(sum);
            return sum != 0;
        }

        // The arguments of guest_start.
        void Begins()
        {
            byte[] bytes = Beginning();
            three[0] = Put(bytes, bytes.Length) + 4;
            three[1] = bytes.Length - 4;
            three[2] = BitConverter.ToInt32(bytes, 0);
        }

        void Began(long result)
        {
            if (result == 0)
                Fail.Limit("the script engine has too little memory to start");
            isStopped = false;
        }

#if !WASM_NO_PAUSE
        // guest_start, or guest_run for the library, while the engine starts over many frames.
        Execution starting;

        /// <summary>As the other <see cref="Start(Instance)"/>, over many frames: call it in each frame with the same arguments, until it says true. It goes on for about so many milliseconds. Then no script can run before it is done.
        /// One step can take longer, when the engine calls a large function for the first time: some milliseconds on a cheap phone.</summary>
        /// <param name="library">A script that belongs to the start, or null. It runs to its end or to its first await, as in <see cref="Run"/>, also in an engine that has started already.</param>
        /// <exception cref="ScriptError">A mistake in the library. The engine has started all the same.</exception>
        public bool StartFor(Instance instance, double milliseconds, string library = null, string name = "library")
        {
            if (depth > 0)
                Fail.State(
                    "the engine starts, and a method of the game that its library called wants to go on with that"
                );
            var watch = Stopwatch.StartNew();
            // Take refuses another instance in the middle of a start, as it does behind one.
            bool isNew = starting == null || engine != instance,
                stands = false;
            if (isNew)
            {
                Take(instance);
                isStopped = !HasStarted();
                late = null;
            }
            depth = 1;
            try
            {
                if (isNew && isStopped)
                {
                    Function start = Of(instance, "guest_start", "iii:i");
                    Begins();
                    starting = start.Begin(three);
                }
                // Until the engine has started, the call is guest_start.
                if (isStopped)
                {
                    if (stands = !Goes(milliseconds, watch))
                        return false;
                    Began(starting.Result);
                    starting = null;
                }
                if (starting == null)
                {
                    if (library == null)
                        return true;
                    last = null;
                    Pack(name, Plain(library), null);
                    starting = run.Begin(two);
                }
                if (stands = !Goes(milliseconds, watch))
                    return false;
                Answer((int)starting.Result);
                Rested();
            }
            catch (WasmTrap e) when (!isStopped)
            {
                throw Stopped(e);
            }
            finally
            {
                // What the engine did not fetch of an answer stays for it.
                if (stands)
                    depth = 0;
                else
                {
                    starting = null;
                    End();
                }
            }
            return true;
        }

        // As Execution.RunFor, and with the limit of a call for all frames together.
        bool Goes(double milliseconds, Stopwatch watch)
        {
            // Some hundredths of a millisecond.
            while (!starting.Run(20000))
            {
                if (starting.Steps >= engine.Store.MaxSteps)
                {
                    starting.Stop();
                    Fail.Limit(Fail.NoFuel);
                }
                if (starting.IsWaiting || watch.Elapsed.TotalMilliseconds >= milliseconds)
                    return false;
            }
            return true;
        }
#endif

        /// <summary>Takes an instance that goes on from a saved state, in which the same things were given in the same order. Objects of the game that scripts held then are gone. As the last argument of SavedStart.Start it is called for each state that was saved.</summary>
        /// <exception cref="WasmTrap">A class with [Guest] has other members than the one of the state. Its scripts would call the wrong ones, for they know each by its number.</exception>
        public void StartRestored(Instance instance)
        {
            Take(instance);
            Fits(Forget());
        }

        // The engine lets go of the objects and questions of before. Gives the sum of what it was started with, 0 when it was not.
        int Forget()
        {
            bool isWell = false;
            // It can call the game: a script can have a function that runs when something of it is forgotten.
            Begin();
            try
            {
                int sum = (int)Of(engine, "guest_forget", ":i").Call();
                isWell = true;
                return sum;
            }
            finally
            {
                End();
                // SavedStart takes this object for a new engine then.
                if (!isWell)
                    Leave();
            }
        }

        void Fits(int sum)
        {
            if (sum == BitConverter.ToInt32(Beginning(), 0))
                return;
            Leave();
            Fail.Unlinkable(
                "the engine was started for another version of the game, in which a class with [Guest] had other members; begin with a new one, or make its file again for this version"
            );
        }

        // As before First: with the objects that Give brought, and no others.
        void Leave()
        {
#if !WASM_NO_PAUSE
            starting = null;
#endif
            engine = null;
            broken = null;
            isStopped = false;
            state = null;
            ForgetTasks();
            for (int i = roots.Count + 1; i < used; i++)
            {
                if (objects[i] != null)
                    places.Remove(objects[i]);
                objects[i] = null;
                times[i] = 0;
            }
            used = roots.Count + 1;
            freeCount = 0;
        }

        void Take(Instance instance)
        {
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
            // The state of a saved start was of no use after all, and the start begins from the front.
            if (engine != null && engine.IsGone)
                Leave();
#endif
            if (engine != null)
                Fail.State("these scripts have an engine; make a new object for another one");
            room = Of(instance, "guest_room", "i:i");
            run = Of(instance, "guest_run", "ii:i");
            call = Of(instance, "guest_call", "ii:i");
            done = Of(instance, "guest_done", "iii:");
            collect = Of(instance, "guest_collect", ":");
            if (instance.Memory == null)
                Fail.Unlinkable("the script engine has no memory");
            engine = instance;
        }

        // An engine can come from a server. A function of another shape than that in guest.h is no mistake of the game.
        static Function Of(Instance instance, string name, string shape)
        {
            Function f = instance.Function(name);
            if (f.Type.Key != Letters.Parse(shape).Key)
                Fail.Unlinkable("the script engine has another function " + name + " than plugins/guests/guest.h");
            return f;
        }

        /// <summary>Remembers the engine as it is now. When a script has to be stopped at a limit, the engine goes back to this moment, and the next script can run. Who waited then and had no answer still gets it. Who had it since gets an error in its place, and then this moment moves on behind these errors. Without it no script runs any more after that. Takes about a millisecond and as much memory as the engine has.</summary>
        public void Checkpoint()
        {
            Ready();
            state = engine.Copy();
            objectsThen = (object[])objects.Clone();
            freeThen = (int[])free.Clone();
            usedThen = used;
            freeCountThen = freeCount;
            waitingThen = Tasks;
            timesThen = (int[])times.Clone();
            isOutdated = false;
        }

        void Ready()
        {
            if (engine == null)
                Fail.State("the engine has not started: call Start or StartRestored");
#if !WASM_NO_PAUSE
            if (starting != null && depth == 0)
                Fail.State("the engine is on its way: call StartFor in each frame until it says true");
#endif
            Back();
            if (isStopped || broken != null)
                throw new ScriptError(
                    CanGoBack
                        ? "a script was stopped, and the engine goes back to what it remembered when no other call of its store is open; give scripts a store of their own"
                        : "a script was stopped before, and Checkpoint was never called"
                );
        }

        void Begin()
        {
            if (depth++ == 0)
                late = null;
        }

        // The engine is at rest.
        void Rested()
        {
            if (depth == 1 && late != null)
                ExceptionDispatchInfo.Capture(late).Throw();
        }

        void End()
        {
            depth--;
            packed.Discard();
        }

        long Put(byte[] bytes, int length)
        {
            turns++;
            // Never none: a place of 0 would look like no memory.
            one[0] = length + 1;
            long to = room.Call(one);
            if (to == 0)
                Fail.Limit("the script engine has no memory for " + length + " bytes");
            engine.Memory.Write((int)to, new ReadOnlySpan<byte>(bytes, 0, length));
            return to;
        }

        /// <summary>Runs a script and gives the value of its last expression in JavaScript, or what it returns in Lua: null, bool, double, string, byte[], object[], a dictionary, or an object of the game. In JavaScript a value that cannot cross, such as a function, is null. A script that waits gives null and goes on in <see cref="GuestHost.Update"/>.</summary>
        /// <param name="name">For messages, such as "shop.js".</param>
        /// <exception cref="ScriptError"/>
        public object Run(string code, string name = "script")
        {
            Fail.IfNull(code, nameof(code));
            return Ask(run, name, Plain(code), null);
        }

        // Editors of Windows put this in front of a file, and Lua takes it for a part of the script.
        static string Plain(string code)
        {
            return code.Length > 0 && code[0] == '\uFEFF' ? code.Substring(1) : code;
        }

        /// <summary>Calls a global function of the scripts. Arguments: null, bool, numbers, string, byte[], arrays, Dictionary&lt;string, object&gt;, and types with [Guest]. An array whose type is not object[] is one argument.</summary>
        /// <exception cref="ScriptError"/>
        public object Call(string function, params object[] arguments)
        {
            Fail.IfNull(function, nameof(function));
            // C# takes each array of a class for the list itself. One of texts or heroes is meant as one argument.
            if (arguments != null && arguments.GetType() != typeof(object[]))
                arguments = new object[] { arguments };
            return Ask(call, function, null, arguments);
        }

        object Ask(Function f, string name, string code, object[] arguments)
        {
            Ready();
            if (packed.Length != 1)
                Fail.State("a script cannot run while a value for another one is written");
            if (depth >= MaxNested)
                throw new ScriptError(
                    "a script and the game call each other more than "
                        + MaxNested
                        + " times inside of each other: MaxNested"
                );
            Begin();
            last = null;
            try
            {
                return Asks(f, name, code, arguments);
            }
            catch (WasmTrap e)
            {
                throw Stopped(e);
            }
            finally
            {
                End();
            }
        }

        // What Ask does. Not inside of its try, where clang makes more code of it.
        object Asks(Function f, string name, string code, object[] arguments)
        {
            Pack(name, code, arguments);
            object r = Answer((int)f.Call(two));
            Rested();
            return r;
        }

        // The arguments of guest_run and guest_call, in two.
        void Pack(string name, string code, object[] arguments)
        {
            packed.Give(name ?? "script");
            if (code != null)
                packed.Give(code);
            if (arguments != null)
                foreach (object x in arguments)
                    packed.GiveAny(x);
            two[0] = Send(out two[1]);
        }

        // Gives the engine what is packed.
        long Send(out long length)
        {
            length = packed.Length;
            long to = Put(packed.Goes, packed.Length);
            packed.Clear();
            return to;
        }

        // The place of an answer: its length, and then as C# gives its own.
        object Answer(int at)
        {
            Memory memory = engine.Memory;
            int length = memory.ReadInt(at);
            if ((uint)length > (uint)MaxBytes)
                Fail.Limit("the answer takes more than " + MaxBytes + " bytes");
            packed.Load(memory.Read(at + 4, length));
            string error;
            try
            {
                if (packed.Status() == Packed.Good)
                    return packed.Any();
                error = packed.Text();
            }
            catch (Exception e) when (Packed.IsWrong(e))
            {
                throw new ScriptError("the script gave what C# cannot take: " + e.Message);
            }
            throw Error(error);
        }

        // Whether an engine wrote the beginning of a message and the script nothing: "Error: " of JavaScript, "shop:2: " of Lua and Python.
        static bool IsPlace(string message, int length)
        {
            int number = length - 3;
            while (number > 0 && message[number] >= '0' && message[number] <= '9')
                number--;
            return string.CompareOrdinal(message, 0, "Error: ", 0, 7) == 0 && length == 7
                || number > 0 && number < length - 3 && message[number] == ':' && message.IndexOf(' ') == length - 1;
        }

        // The message, and in further lines the calls.
        ScriptError Error(string text)
        {
            int line = text.IndexOf('\n');
            string message = line < 0 ? text : text.Substring(0, line),
                calls = line < 0 ? "" : text.Substring(line + 1);
            Exception cause = last != null && message.EndsWith(last.Message, StringComparison.Ordinal) ? last : null;
            last = null;
            // It went through a script on its way, which a method of the game had called, and has the place where it began. Each script between would put its own in front, and the reason came last.
            if (
                cause is ScriptError one
                && one.Calls.Length > 0
                && IsPlace(message, message.Length - one.Message.Length)
            )
                return new ScriptError(one.Message, calls, cause);
            // "    at open (shop:2:8)": JavaScript says the place here only, and the log of a phone often has the message only. So it stands in front, as Lua and Python have it.
            for (int i = 0, end; i < calls.Length && string.CompareOrdinal(calls, i, "    at ", 0, 7) == 0; i = end + 1)
            {
                end = calls.IndexOf('\n', i);
                if (end < 0)
                    end = calls.Length;
                int open = calls.LastIndexOf('(', end - 1, end - i),
                    from = open < 0 ? i + 7 : open + 1;
                // A function of the game has no place in the script: the one that called it has.
                if (string.CompareOrdinal(calls, from, "native)", 0, 7) == 0)
                    continue;
                message = calls.Substring(from, end - from).TrimEnd(')') + ": " + message;
                break;
            }
            return new ScriptError(message, calls, cause);
        }

        // The engine stands in the middle of its work. The outermost call puts it back, and those inside end with the same trap.
        Exception Stopped(WasmTrap e)
        {
            broken = broken ?? e;
            if (depth > 1)
                return broken;
            e = broken;
            broken = null;
            ForgetTasks();
            // Its objects have other numbers from now on.
            packed.Clear();
            isStopped = true;
            Back();
            return new ScriptError(
                e.Kind == TrapKind.Limit ? "the script was stopped: " + e.Message : e.Message,
                "",
                e
            );
        }

        bool CanGoBack
        {
            get { return state != null; }
        }

        internal override void Back()
        {
            // While another call of the store is open, it waits for the next Update or Run.
            if (state == null || !engine.Store.IsIdle)
                return;
            if (!isStopped)
            {
                if (isOutdated)
                {
                    isOutdated = false;
                    Checkpoint();
                }
                return;
            }
            engine.GoBack(state);
            objects = (object[])objectsThen.Clone();
            free = (int[])freeThen.Clone();
            used = usedThen;
            freeCount = freeCountThen;
            Tasks = waitingThen;
            times = (int[])timesThen.Clone();
            places.Clear();
            for (int i = 1; i < used; i++)
                if (objects[i] != null)
                    places.Add(objects[i], i);
            isStopped = isOutdated = false;
        }

        // ---- answers that come later

        internal int Await(AnyTask task, Action<Packed, AnyTask> end)
        {
            int number = ++nextTask;
            Wait(engine.Store, number, task, t =>
            {
                Begin();
                try
                {
                    Came(number, t, end);
                }
                catch (WasmTrap e)
                {
                    throw Stopped(e);
                }
                finally
                {
                    End();
                }
            });
            return number;
        }

        // An answer goes to the engine.
        void Came(int number, AnyTask task, Action<Packed, AnyTask> end)
        {
            try
            {
                if (task == null)
                {
                    isOutdated = true;
                    Fail.State(
                        "a script was stopped, and the engine went back; the answer to this question came before that and does not come again"
                    );
                }
                end(packed, task);
            }
            catch (Exception e) when (broken == null)
            {
                last = e;
                packed.Fail(e);
            }
            three[1] = Send(out three[2]);
            three[0] = number;
            done.Call(three);
            Rested();
        }
    }
}

namespace PocketWasm
{
    partial class Store
    {
        // Whether no call is open, not even one that waits: what Idle asks for.
        internal bool IsIdle
        {
            get { return nesting == 0
#if !WASM_NO_STACKS
                    && stackCount == 0
#endif
#if !WASM_NO_PAUSE
                    && paused == null && apartCount == 0
#endif
                ; }
        }
    }
}
#endif
