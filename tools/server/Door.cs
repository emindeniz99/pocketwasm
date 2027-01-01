// The game of a server that is not .NET. Scripts find its functions as they find those of a class with [Guest], and each call goes out to the server: GAME=tools/server/Door.cs tools/server/build.sh OUT. samples/server/java answers it.
// The module then asks for one function, game.call(at, length, room). A question stands at that place in UTF-8. The server writes the answer there and gives its length, or writes nothing when it is longer than room: then the module asks for it again, with a length of -1.
//   ""                    what there is, a line for each: the name for scripts, then "c TYPE", then "g NAME  RESULT" for a value and "m NAME PARAMETERS RESULT" for a method. A letter for each type: s text, i and l whole number of 32 and 64 bits, d number, b true or false, v nothing, j anything that JSON has
//   "NAME\n[ARGUMENTS]"   "+" and the result as JSON, or "-" and what the script gets as an error
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PocketWasm.Generated;

static partial class Program
{
    sealed class Game : IGuest
    {
        // Pinned, so that its place in the memory stays.
        static byte[] room = GC.AllocateUninitializedArray<byte>(1 << 16, true);

        // For each member its name, the letters of its parameters, and that of its result.
        readonly string[][] members;

        public GuestType Type { get; }

        public Game()
        {
            string[] lines = Ask("").Split('\n');
            members = new string[lines.Length - 2][];
            var text = new StringBuilder(lines[1]);
            for (int i = 0; i < members.Length; i++)
            {
                string[] parts = lines[i + 2].Split(' ');
                text.Append('\n').Append(parts[0]).Append(' ').Append(parts[1]);
                members[i] = parts.AsSpan(1).ToArray();
            }
            Type = new GuestType(lines[0], text.ToString(), null, null);
        }

        // What a person reads when a script gives the game itself.
        public override string ToString() => Type.Text.Split('\n')[0].Substring(2);

        public void Call(int member, Packed p)
        {
            string[] m = members[member];
            var arguments = new JsonArray();
            foreach (char type in m[1])
                arguments.Add(Argument(type, p.Next()));
            string answer = Ask(m[0] + "\n" + arguments.ToJsonString());
            if (answer[0] == '-')
                throw new InvalidOperationException(answer.Substring(1));
            object result = Result(JsonNode.Parse(answer.AsSpan(1).ToString()));
            p.GiveAny(m[2] == "d" && result != null ? Convert.ToDouble(result, CultureInfo.InvariantCulture) : result);
        }

        static JsonNode Argument(char type, Packed p)
        {
            switch (type)
            {
                case 's':
                    return p.Text();
                case 'i':
                    return p.Long(int.MinValue, int.MaxValue);
                case 'l':
                    return p.Long(long.MinValue, long.MaxValue);
                case 'b':
                    return p.Bool();
                case 'd':
                    // JSON has no NaN and no Infinity: those go as a text.
                    double number = p.Double();
                    return double.IsFinite(number) ? number : number.ToString(CultureInfo.InvariantCulture);
                default:
                    return p.IsNull() ? null : Node(p.Any());
            }
        }

        // As Value, and a number without a point stays a whole one: Lua shows 7 and 7.0.
        static object Result(JsonNode n)
        {
            if (n is JsonArray list)
            {
                var all = new object[list.Count];
                for (int i = 0; i < all.Length; i++)
                    all[i] = Result(list[i]);
                return all;
            }
            if (n is JsonObject fields)
            {
                var all = new Dictionary<string, object>();
                foreach (var one in fields)
                    all[one.Key] = Result(one.Value);
                return all;
            }
            if (n != null && n.GetValueKind() == JsonValueKind.Number)
                return long.TryParse(
                    n.ToJsonString(),
                    NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture,
                    out long whole
                )
                    ? whole
                    : (object)(double)n;
            return Value(n);
        }

        static string Ask(string question)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(question);
            if (room.Length < bytes.Length)
                room = GC.AllocateUninitializedArray<byte>(bytes.Length, true);
            bytes.CopyTo(room, 0);
            int length = Asked(Marshal.UnsafeAddrOfPinnedArrayElement(room, 0), bytes.Length, room.Length);
            if (length > room.Length)
            {
                room = GC.AllocateUninitializedArray<byte>(length, true);
                length = Asked(Marshal.UnsafeAddrOfPinnedArrayElement(room, 0), -1, length);
            }
            return Encoding.UTF8.GetString(room, 0, length);
        }

        [DllImport("game", EntryPoint = "call"), WasmImportLinkage]
        static extern int Asked(IntPtr at, int length, int room);
    }
}
