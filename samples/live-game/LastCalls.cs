// The last calls of a plugin or a script into the game, for the report of a failure. It knows nothing of Unity. docs/live-game.md
#nullable disable
using System;
using System.Globalization;
using PocketWasm;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace LiveGame
{
    /// <summary>
    /// Writes down which functions of the game were called, with what and with which answer. Nothing in it says who plays: of a text it has the length, a number above 999,999 can be a player or a purchase and becomes #, and one with a point keeps three digits, so that it is no place on a map.
    /// A call makes no garbage. The texts are made when somebody asks.
    /// </summary>
    public sealed class LastCalls
    {
        const int Most = 24,
            Columns = 7, // six values and the answer
            Letters = 1500;
        readonly string[] names = new string[Most];
        readonly int[] members = new int[Most];
        readonly char[] kinds = new char[Most * Columns];
        readonly long[] values = new long[Most * Columns];
        readonly string[] hidden;
        long count; // with an int a game that nobody closes would come to its end in some days
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        readonly PocketWasm.Generated.GuestType[] types = new PocketWasm.Generated.GuestType[Most];
#endif

        /// <param name="hidden">Functions whose values and answers stay on the phone, such as "game.login".</param>
        public LastCalls(params string[] hidden)
        {
            this.hidden = hidden ?? new string[0];
        }

        /// <summary>For Imports.Each.</summary>
        public HostFunction Each(string[] names, HostFunction function)
        {
            string module = names[0],
                name = names[1],
                type = names[2];
            // What the engine gives itself: a line for the Console is some calls, and none of them is of the game.
            if (
                "|app|http|lower|wasi|wasi_snapshot_preview1|".Contains("|" + module + "|")
                || module.StartsWith("stacks-", StringComparison.Ordinal)
                || name.StartsWith("[resource-drop]", StringComparison.Ordinal)
            )
                return function;
            if (module == "guest")
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
                return name == "call" && function.Target is ScriptHost scripts
                    ? c => Script(scripts, function, c)
                    : function;
#else
                return function;
#endif
            // guest:game/game [method]hero.heal is game.hero.heal.
            string said = module.Substring(module.IndexOf('/') + 1) + "." + name.Substring(name.IndexOf(']') + 1);
            // Without a type nobody knows here what the values are.
            int takes = type == null ? 0 : type.IndexOf(':');
            char gives =
                type == null ? 'o'
                : takes + 1 < type.Length ? type[takes + 1]
                : '.';
            return c =>
            {
                long me = Begin(said);
                for (int i = 0; i < takes && i < Columns - 1; i++)
                    Note(me, i, type[i], type[i] == 'i' ? c.Int(i) : c.Long(i));
                long answer = function(c);
                Note(me, Columns - 1, gives, answer);
                return answer;
            };
        }

        long Begin(string name)
        {
            int at = (int)(count++ % Most);
            names[at] = name;
            Array.Clear(kinds, at * Columns, Columns);
            return count;
        }

        // me: the number of the call. A long call can end when another one has its place.
        void Note(long me, int column, char kind, long value)
        {
            if (count - me >= Most)
                return;
            int at = (int)((me - 1) % Most) * Columns + column;
            kinds[at] = kind;
            values[at] = value;
        }

#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        // docs/another-engine.md has the form of the values.
        long Script(ScriptHost scripts, HostFunction function, Call c)
        {
            long me = Begin(null);
            int place = (int)((me - 1) % Most),
                at = c.Int(2),
                length = Math.Max(0, Math.Min(c.Int(3), 200));
            types[place] = scripts.TypeOf(c.Int(0));
            members[place] = c.Int(1);
            ReadOnlySpan<byte> bytes = c.Memory.Read(at, length);
            for (int i = 0, from = 0; i < Columns - 1 && from < length; i++)
                from = Value(me, i, bytes, from);
            long size = function(c);
            // Below zero: a long answer, which the engine fetches later.
            bytes = c.Memory.Read(at, (int)Math.Max(0, Math.Min(size, 10)));
            if (bytes.Length < 2 || bytes[0] != 0)
                Note(
                    me,
                    Columns - 1,
                    bytes.Length > 0 && bytes[0] == 2 ? 'w'
                        : bytes.Length > 0 ? 'x'
                        : 'o',
                    0
                );
            else
                Value(me, Columns - 1, bytes, 1);
            return size;
        }

        // Notes the value and gives where the next one begins. Behind a list nobody looks.
        int Value(long me, int column, ReadOnlySpan<byte> bytes, int at)
        {
            int kind = bytes[at],
                size = kind < 3 ? 0
                : kind == 4 || kind == 5 ? 8
                : 4;
            if (at + 1 + size > bytes.Length)
                return bytes.Length;
            long x = kind;
            if (size > 0)
                x = 0;
            for (int i = size; i > 0; i--)
                x = x << 8 | bytes[at + i];
            if (size == 4)
                x = (int)x;
            Note(me, column, "0iiildtboooo"[Math.Min(kind, 11)], kind < 3 ? kind - 1 : x);
            return kind == 6 || kind == 7 ? (int)Math.Min(bytes.Length, at + 5 + Math.Max(0, x))
                : kind < 6 || kind == 11 ? at + 1 + size + (kind == 11 ? 4 : 0)
                : bytes.Length;
        }
#endif

        /// <summary>A line for each call, the last one at the end: game.pay 30 text:5 = 1. Without an answer it did not come back.</summary>
        public override string ToString()
        {
            string all = "";
            for (long i = count; i > 0 && i > count - Most; i--)
            {
                int at = (int)((i - 1) % Most);
                string line = names[at];
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
                if (line == null)
                {
                    // "c Hero", and then "m heal" for each member.
                    string[] lines = types[at]?.Text.Split('\n') ?? new string[0];
                    line = lines.Length == 0 ? "an object that is gone" : types[at].Root ?? lines[0].Substring(2);
                    line += "." + ((uint)members[at] < lines.Length - 1 ? lines[members[at] + 1].Substring(2) : "?");
                }
#endif
                bool isHidden = Array.Exists(hidden, x => Plain(x) == Plain(line));
                for (int k = 0; k < Columns; k++)
                {
                    char kind = kinds[at * Columns + k];
                    if (kind != 0)
                        line +=
                            (k == Columns - 1 ? " = " : " ") + (isHidden ? "?" : Show(kind, values[at * Columns + k]));
                }
                if (all.Length + line.Length > Letters)
                    break;
                all = line + "\n" + all;
            }
            return all;
        }

        // A compiled plugin says log-in, and a script logIn.
        static string Plain(string name)
        {
            return name.Replace("-", "").ToLowerInvariant();
        }

        static string Show(char kind, long x)
        {
            switch (kind)
            {
                case 'i':
                case 'l':
                    return x > 999999 || x < -999999 ? "#" : x.ToString(CultureInfo.InvariantCulture);
                case 'f':
                case 'd':
                    double d = kind == 'f' ? Bits.Float(x) : Bits.Double(x);
                    return Math.Abs(d) > 999999 ? "#" : d.ToString("G3", CultureInfo.InvariantCulture);
                case 't':
                    return "text:" + x;
                case 'b':
                    return "bytes:" + x;
                case '0':
                    return "null";
                case '.':
                    return "done";
                case 'w':
                    return "later";
                case 'x':
                    return "error";
                default:
                    return "...";
            }
        }
    }
}
