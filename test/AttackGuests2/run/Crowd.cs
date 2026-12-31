// 100 scripts in one engine, whose answers come in any order, against the same scripts one after the other.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PocketWasm;

static class Crowd
{
    const string Js =
            @"function helper(id, x) { let r = id; for (const c of String(x)) r = (r * 31 + c.charCodeAt(0)) % 1000003; return r }
async function work(id, steps, ends) {
  const mine = [], heroes = []; let h = id;
  for (let i = 0; i < steps; i++) {
    const a = await game.ask(id + ':' + i + ':' + h);
    mine.push(a); heroes.push(game.make()); heroes[i].name = a; heroes[i].heal(i);
    h = helper(id, mine.join()); h = (h + Number(game.call(id + ' ' + a.length))) % 1000003;
    if (i === ends) throw new Error('ends ' + id + ' ' + h);
    for (const x of heroes) h = (h * 7 + x.hp + x.name.length) % 1000003;
    try { await game.try(id + '?' + i) } catch (e) { h = (h + e.message.length) % 1000003 }
    if (i % 3 == 1) heroes[i - 1] = game.make();
  }
  game.say(id + ' ' + h);
}
function start(id, steps, ends) { work(id, steps, ends).catch(e => game.say(id + ' ' + e.message)) }
function back(id, x) { return helper(id, x) }",
        Lua =
            @"function helper(id, x) local r = id for c in tostring(x):gmatch('.') do r = (r * 31 + c:byte()) % 1000003 end return r end
function work(id, steps, ends)
  local mine, heroes, h = {}, {}, id
  for i = 0, steps - 1 do
    local a = game.ask(id .. ':' .. i .. ':' .. h)
    mine[#mine + 1] = a heroes[i] = game.make() heroes[i].name = a heroes[i]:heal(i)
    h = helper(id, table.concat(mine, ',')) h = (h + tonumber(game.call(id .. ' ' .. #a))) % 1000003
    if i == ends then error('ends ' .. id .. ' ' .. h, 0) end
    for k = 0, i do local x = heroes[k] h = (h * 7 + x.hp + #x.name) % 1000003 end
    local ok, e = pcall(game.try, id .. '?' .. i) if not ok then h = (h + #e) % 1000003 end
    if i % 3 == 1 then heroes[i - 1] = game.make() end
  end
  game.say(id .. ' ' .. h)
end
function start(id, steps, ends) id = id // 1 steps = steps // 1 ends = ends // 1 local ok, e = pcall(work, id, steps, ends) if not ok then game.say(id .. ' ' .. e) end end
function back(id, x) return helper(id // 1, x // 1) end",
        Python =
            @"def helper(id, x):
  r = id
  for c in str(x): r = (r * 31 + ord(c)) % 1000003
  return r
async def work(id, steps, ends):
  mine, heroes, h = [], [], id
  for i in range(steps):
    a = await game.ask(f'{id}:{i}:{h}')
    mine.append(a); heroes.append(game.make()); heroes[i].name = a; heroes[i].heal(i)
    h = helper(id, ','.join(mine)); h = (h + int(game.call(f'{id} {len(a)}'))) % 1000003
    if i == ends: raise ValueError(f'ends {id} {h}')
    for x in heroes: h = (h * 7 + x.hp + len(x.name)) % 1000003
    try: await game.try_(f'{id}?{i}')
    except GameError as e: h = (h + len(str(e))) % 1000003
    if i % 3 == 1: heroes[i - 1] = game.make()
  game.say(f'{id} {h}')
async def start(id, steps, ends):
  try: await work(id, steps, ends)
  except ValueError as e: game.say(f'{id} {e}')
def back(id, x): return helper(id, x)";

    static string Reply(string question)
    {
        if (question.Contains("?"))
            return question.EndsWith("2") ? null : "good";
        int h = 17;
        foreach (char c in question)
            h = unchecked(h * 31 + c);
        return new string((char)('a' + (h & 15)), (h >> 4 & 63) + 1) + question;
    }

    static void Give(TaskCompletionSource<string> to, string question)
    {
        string r = Reply(question);
        if (r == null)
            to.SetException(new InvalidOperationException("no: " + question));
        else
            to.SetResult(r);
    }

    static Game Make(Func<ScriptHost> scripts)
    {
        return new Game
        {
            Back = what =>
            {
                string[] parts = what.Split(' ');
                return scripts().Call("back", int.Parse(parts[0]), int.Parse(parts[1]));
            },
        };
    }

    public static int All(string folder, string known)
    {
        var tests = new Tests(known, "crowd");
        Script.From(folder);
        const int count = 100,
            steps = 7;
        foreach (string l in Script.Languages)
        {
            string of = ", " + l,
                code = Script.Of(l, Js, Lua, Python);
            int ends(int id) => id % 11 == 3 ? id % 5 : -1;
            // One after the other.
            ScriptHost s = null;
            Game game = Make(() => s);
            s = Script.New(game, l, out _);
            s.Run(code);
            for (int i = 0; i < count; i++)
            {
                s.Call("start", i, steps, ends(i));
                Alone(game, s);
            }
            var want = new HashSet<string>(game.Said);
            tests.Same("scripts one after the other" + of, want.Count + " " + game.Said.Count, count + " " + count);

            // All at once, in any order.
            int wrong = 0;
            string shown = "";
            for (int seed = 0; seed < 12; seed++)
            {
                var random = new Random(seed);
                ScriptHost t = null;
                Game g = Make(() => t);
                t = Script.New(g, l, out _);
                t.Run(code);
                int[] order = Enumerable.Range(0, count).OrderBy(x => random.Next()).ToArray();
                int next = 0;
                for (int turn = 0; turn < 100000 && (next < count || t.IsWaiting); turn++)
                {
                    if (next < count && random.Next(3) == 0)
                    {
                        t.Call("start", order[next], steps, ends(order[next]));
                        next++;
                    }
                    for (int k = random.Next(5); k > 0 && g.Asked.Count > 0; k--)
                    {
                        int at = random.Next(g.Asked.Count);
                        TaskCompletionSource<string> one = g.Asked[at];
                        string what = g.Questions[at];
                        g.Asked.RemoveAt(at);
                        g.Questions.RemoveAt(at);
                        Give(one, what);
                    }
                    if (random.Next(2) == 0)
                        t.Update();
                }
                if (g.Said.Count != count || !want.SetEquals(g.Said))
                {
                    wrong++;
                    shown = g.Said.Count + " lines, such as " + g.Said.FirstOrDefault(x => !want.Contains(x));
                }
            }
            tests.Check("100 scripts at once" + of, wrong == 0, shown);

            // 40 scripts wait when the game remembers the engine. Others run on, one of them for ever. Of the 40 those go on from there that had no answer yet, and do everything. The others end with an error at that place: what they did for their answer stays done. Nobody else says a word, and no object stays.
            wrong = 0;
            shown = "";
            for (int seed = 0; seed < 6; seed++)
            {
                var random = new Random(seed);
                ScriptHost t = null;
                Game g = Make(() => t);
                t = Script.New(g, l, out Instance engine, new Limits { Fuel = 100000000, Bytes = 128 << 20 });
                t.Run(code);
                const string behind = "does not come again";
                int untold = 0;
                t.Failed += e => untold += e.Message.Contains(behind) ? 1 : 1000;
                for (int i = 0; i < 40; i++)
                    t.Call("start", i, steps, ends(i));
                t.Checkpoint();
                var asked = new List<(TaskCompletionSource<string>, string)>();
                for (int i = 0; i < g.Asked.Count; i++)
                    asked.Add((g.Asked[i], g.Questions[i]));
                for (int turn = 0; turn < 60; turn++)
                {
                    if (g.Asked.Count > 0)
                    {
                        int at = random.Next(g.Asked.Count);
                        Give(g.Asked[at], g.Questions[at]);
                        g.Asked.RemoveAt(at);
                        g.Questions.RemoveAt(at);
                    }
                    t.Update();
                    if (random.Next(3) == 0)
                        t.Call("start", 40 + turn, steps, ends(40 + turn));
                }
                int objects = t.Objects;
                string end = Script.End(() =>
                    t.Run(
                        Script.Of(l, "for (;;) game.make()", "while true do game.make() end", "while True: game.make()")
                    )
                );
                if (!end.StartsWith("ScriptError"))
                    shown = "the endless script: " + end;
                g.Said.Clear();
                g.Asked.Clear();
                g.Questions.Clear();
                // Question i is that of script i: no other one was asked before Checkpoint.
                var expected = new List<string>();
                int silent = 0;
                for (int i = 0; i < 40; i++)
                    if (!asked[i].Item1.Task.IsCompleted)
                        expected.Add(want.First(x => x.StartsWith(i + " ")));
                    else if (l == "python")
                        silent++;
                    else
                        expected.Add(i + " " + behind);
                if (expected.Count(x => x.Contains(behind)) + silent is var had && (had < 5 || had > 35))
                    shown = "too few of one kind: " + had;
                foreach ((TaskCompletionSource<string> one, string what) in asked)
                    if (!one.Task.IsCompleted)
                    {
                        g.Asked.Add(one);
                        g.Questions.Add(what);
                    }
                for (int turn = 0; turn < 100000 && t.IsWaiting; turn++)
                {
                    if (g.Asked.Count > 0)
                    {
                        int at = random.Next(g.Asked.Count);
                        Give(g.Asked[at], g.Questions[at]);
                        g.Asked.RemoveAt(at);
                        g.Questions.RemoveAt(at);
                    }
                    t.Update();
                }
                List<string> said = g
                    .Said.Select(x => x.Contains(behind) ? x.Substring(0, x.IndexOf(' ')) + " " + behind : x)
                    .ToList();
                foreach (string x in expected)
                    if (!said.Remove(x))
                        shown = "missing: " + x;
                if (said.Count > 0)
                    shown = said.Count + " too many: " + said[0];
                if (untold != silent)
                    shown = untold + " errors for the game and not " + silent;
                for (int i = 0; i < 8; i++)
                {
                    t.Run(Script.Of(l, "1", "return 1", "1"));
                    engine.Function("guest_collect").Call();
                }
                if (t.Objects != 1)
                    shown = t.Objects - 1 + " objects are left";
                if (shown != "")
                {
                    wrong++;
                    shown = "seed " + seed + ": " + shown;
                    break;
                }
            }
            tests.Check("scripts that waited, after another one was stopped" + of, wrong == 0, shown);
        }
        return tests.Done();
    }

    static void Alone(Game game, ScriptHost s)
    {
        while (game.Asked.Count > 0)
        {
            TaskCompletionSource<string> one = game.Asked[0];
            string what = game.Questions[0];
            game.Asked.RemoveAt(0);
            game.Questions.RemoveAt(0);
            Give(one, what);
            s.Update();
        }
    }
}
