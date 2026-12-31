// later parts: what this app says of itself, for a server.
// later FOLDER EMPTY [NAME...]: runs what came as files into FOLDER: run.sh. Each line of list.txt there: NAME | MODULE | THE MODULE BETWEEN | THE FOLDER IT BEGINS WITH | ARGUMENTS | WHAT TO CALL | WHAT COMES OF IT.
//   The module between: "no requests" stands for a game that has not the tick Requests of modules.
//   What to call: "run NAME", a program; NAME(1, "a text"), and with ">" in front the result is the place of a text; more than one with ";" between them. Or "event".
//   What comes of it: a regular expression for what it said, "=>" and the results, or "@FILE" for what it said alone.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace LaterTests
{
    static class Program
    {
        static int Main(string[] a)
        {
            if (a[0] == "parts")
            {
                Console.WriteLine(PocketWasm.Module.Parts);
                return 0;
            }
            return Run(
                name => File.ReadAllBytes(Path.Combine(a[0], name)),
                a[1],
                Console.WriteLine,
                a.Skip(2).ToArray()
            );
        }

        /// <summary>Also for unity/Trial. Gives how many are wrong.</summary>
        public static int Run(Func<string, byte[]> file, string empty, Action<string> say, params string[] only)
        {
            int wrong = 0,
                all = 0;
            foreach (string line in Lines(file("list.txt")))
            {
                string[] p = line.Split(new[] { '|' }, 7).Select(x => x.Trim()).ToArray();
                if (only.Length > 0 && !only.Contains(p[0]))
                    continue;
                all++;
                string got;
                try
                {
                    got = p[5] == "event" ? Game.Event(file(p[1])) : Play(p, file, Path.Combine(empty, p[0]));
                }
                catch (Exception e)
                {
                    got = e.GetType().Name + ": " + e.Message + (e as PocketWasm.WasmTrap)?.Calls;
                }
                bool isRight =
                    p[6][0] == '@'
                        ? got.StartsWith(
                            Encoding.UTF8.GetString(file(p[6].Substring(1))) + "=>",
                            StringComparison.Ordinal
                        )
                        : Regex.IsMatch(got, p[6]);
                if (!isRight)
                    wrong++;
                say(
                    (isRight ? "ok     " : "WRONG  ")
                        + p[0]
                        + (isRight ? "" : ": " + (got.Length > 600 ? got.Substring(0, 600) : got))
                );
            }
            say("later: " + all + " plugins came after the game, " + wrong + " wrong");
            return all == 0 ? 1 : wrong;
        }

        static IEnumerable<string> Lines(byte[] text)
        {
            return Encoding
                .UTF8.GetString(text)
                .Split('\n')
                .Select(x => x.Trim())
                .Where(x => x.Length > 0 && x[0] != '#');
        }

        static string Play(string[] p, Func<string, byte[]> file, string folder)
        {
            bool asks = p[2] != "no requests";
            string between = p[2].Length == 0 || !asks ? null : p[2];
            var game = new Game(
                file(p[1]),
                "wasi_snapshot_preview1",
                between == null ? null : file(between),
                file("files.wasm"),
                folder,
                p[4].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries),
                asks
            );
            try
            {
                // "FOLDER: a.txt b.txt", for nobody can list what a server has.
                string[] begins = p[3].Split(new[] { ' ', ':' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string one in begins.Skip(1))
                    game.File(one, file(begins[0] + "/" + one));
                var results = new List<string>();
                foreach (string call in p[5].Split(';').Select(x => x.Trim()))
                    results.Add(Step(game, call));
                return game.Said + "=> " + string.Join(" ", results);
            }
            finally
            {
                game.Close();
            }
        }

        static string Step(Game game, string call)
        {
            if (call.StartsWith("run ", StringComparison.Ordinal))
                return game.Run(call.Substring(4)).ToString();
            if (call.StartsWith("file ", StringComparison.Ordinal))
                return Encoding.UTF8.GetString(game.File(call.Substring(5)));
            bool isText = call[0] == '>';
            int at = call.LastIndexOf('(');
            string name = call.Substring(isText ? 1 : 0, at - (isText ? 1 : 0));
            object[] arguments = call.Substring(at + 1, call.Length - at - 2)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Select(x => x[0] == '"' ? (object)x.Trim('"') : long.Parse(x))
                .ToArray();
            long[] results = game.Call(name, arguments);
            if (!isText)
                return string.Join(" ", results);
            string text = game.Text(results[0]);
            game.Call("cabi_post_" + name, results[0]);
            return text;
        }
    }
}
