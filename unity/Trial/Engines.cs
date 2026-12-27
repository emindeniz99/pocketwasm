#if WASM_TRIAL
// The engines for scripts with one class of the game: docs/guests.md. What a player waits for, what nine small games take, and what a call into C# takes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using WasmCore;

namespace WasmTrial
{
    [Guest]
    public sealed partial class Unit
    {
        public int Hp { get; private set; } = 40;

        public int Heal(int points)
        {
            return Hp += points;
        }
    }

    [Guest("game")]
    public sealed partial class Bridge
    {
        [GuestHidden]
        public System.Threading.Tasks.TaskCompletionSource<string> Window;

        public Unit Hero { get; } = new Unit();

        public System.Threading.Tasks.Task<string> Ask()
        {
            return (Window = new System.Threading.Tasks.TaskCompletionSource<string>()).Task;
        }

        public int Pay(int price)
        {
            throw new InvalidOperationException("not enough gold");
        }
    }

    public sealed partial class Trial
    {
        IEnumerator Engines()
        {
            Attached.On = false;
            string games = null;
            foreach (
                (string name, string end, string calls, string asks) in new[]
                {
                    (
                        "quickjs",
                        ".js",
                        "for (let i = 0; i < 5000; i++) game.hero.heal(1); game.hero.hp",
                        "async function f() { const a = await game.ask(); try { game.pay(1) } catch (e) { console.log(a + ' ' + e.message) } } f(); 1"
                    ),
                    (
                        "lua",
                        ".lua",
                        "for i = 1, 5000 do game.hero:heal(1) end return game.hero.hp",
                        "local a = game.ask() local good, e = pcall(game.pay, 1) print(a .. ' ' .. e:match('not.*'))"
                    ),
                    (
                        "python",
                        ".py",
                        "for i in range(5000): game.hero.heal(1)\ngame.hero.hp",
                        "a = await game.ask()\ntry: game.pay(1)\nexcept GameError as e: print(a, e)"
                    ),
                }
            )
            foreach (bool isFast in name == "python" ? new[] { false } : new[] { false, true })
            {
                if (!File.Exists(In("engines/" + name + ".wasm")))
                {
                    Say("NOT TRIED: " + name + ". WITH_PYTHON=1 for make.sh builds it");
                    continue;
                }
                string title = isFast ? name + " as C#" : name;
                var results = new List<string>();
                var times = new Dictionary<string, double>();
                string report = "",
                    other = "",
                    slow = null;
                yield return OnThread(() =>
                {
                    var watch = Stopwatch.StartNew();
                    byte[] file = File.ReadAllBytes(In("engines/" + name + ".wasm"));
                    // The ticks Fast JavaScript and Fast Lua are on. A section that means nothing makes it another file, as from a server, and that one is interpreted.
                    if (!isFast)
                        file = file.Concat(new byte[] { 0, 2, 1, 120 }).ToArray();
                    double loaded = watch.Elapsed.TotalMilliseconds;
                    var module = new Module(file);
                    double read = watch.Elapsed.TotalMilliseconds;
                    var game = new Bridge();
                    var scripts = new ScriptHost().Give(game);
                    var store = new Store(new Limits { Bytes = 256 << 20, Fuel = long.MaxValue / 4 });
                    var instance = new Instance(module, new Wasi().AddTo(scripts.AddTo(new Imports()), module), store);
                    if (Array.IndexOf(module.ExportNames, "_initialize") >= 0)
                        instance.Call("_initialize");
                    scripts.First(instance);
                    slow = module.WhySlow;
                    double started = watch.Elapsed.TotalMilliseconds;
                    scripts.Run("");
                    double first = watch.Elapsed.TotalMilliseconds;

                    // Each game three times: "go", then its name and its result.
                    double began = 0;
                    scripts.Printed += line =>
                    {
                        double at = watch.Elapsed.TotalMilliseconds;
                        if (line != "go")
                        {
                            if (!times.TryGetValue(line, out double best))
                                results.Add(line);
                            times[line] = best == 0 ? at - began : Math.Min(best, at - began);
                        }
                        began = watch.Elapsed.TotalMilliseconds;
                    };
                    scripts.Run(File.ReadAllText(In("engines/games" + end)), "games" + end);
                    int count = results.Count;
                    double from = watch.Elapsed.TotalMilliseconds;
                    object hp = scripts.Run(calls);
                    double called = watch.Elapsed.TotalMilliseconds - from;
                    scripts.Run(asks);
                    game.Window.SetResult("yes");
                    scripts.Update();
                    other =
                        Convert.ToInt32(hp) + ", " + string.Join("|", results.GetRange(count, results.Count - count));
                    results.RemoveRange(count, results.Count - count);
                    double sum = 0;
                    foreach (string one in results)
                    {
                        sum += Math.Log(times[one]);
                        report += "\n  " + one + ": " + times[one].ToString("F1");
                    }
                    report =
                        title
                        + ", ms: the file "
                        + loaded.ToString("F1")
                        + ", the module "
                        + (read - loaded).ToString("F1")
                        + ", starts "
                        + (started - read).ToString("F1")
                        + ", the first script "
                        + (first - started).ToString("F1")
                        + ", a game "
                        + Math.Exp(sum / Math.Max(1, results.Count)).ToString("F1")
                        + ", a call to C# "
                        + (called / 5).ToString("F2")
                        + " µs; it wrote to "
                        + (instance.Memory.BytesHeld >> 10)
                        + " KB"
                        + report;
                });
                Say(report);
                if (isFast && slow != null)
                    Say(title + " IS NOT: " + slow);
                Same("calls, an answer and an error in " + title, other, "5040, yes not enough gold");
                string all = string.Join(";", results);
                if (results.Count != 9)
                    Wrong(title + " played " + results.Count + " games of 9");
                Same("the results of the games in " + title, all, games ?? (games = all));
            }
        }
    }
}
#endif
