// What a search takes, for the tables of docs/sql.md: with db.rows over SQLite in C and over ours, and in the script over a list of its own. The best of some rounds, in microseconds.
using System;
using System.Diagnostics;
using WasmCore;
using WasmCore.Samples;

static class Times
{
    const int Heroes = 10000;
    const string Search = "SELECT id, level FROM hero WHERE level > ? ORDER BY level DESC, id LIMIT 10";

    // The same four questions twice. Each gives a number, which has to be the same.
    static readonly string[] names =
    {
        "ten best of 10,000",
        "sum of 10,000",
        "one by its number",
        "100 rows",
        "1,000 rows",
    };
    const string WithSql =
        @"const ask = [
  () => db.rows('"
        + Search
        + @"', 10).reduce((sum, x) => sum + x.id, 0),
  () => db.rows('SELECT sum(level) AS sum FROM hero WHERE id > ?', 10)[0].sum,
  () => db.rows('SELECT level FROM hero WHERE id = ?', 5000)[0].level,
  () => db.rows('SELECT id, level FROM hero WHERE id > ? LIMIT 100', 10).length,
  () => db.rows('SELECT id, level FROM hero WHERE id > ? LIMIT 1000', 10).length,
]
globalThis.run = (i) => ask[i]()";
    const string Alone =
        @"const all = []
for (let id = 1; id <= 10000; id++) all.push({ id, name: 'hero ' + id, level: id * 7919 % 100, luck: id * 0.25 })
const ask = [
  () => all.filter(x => x.level > 10).sort((a, b) => b.level - a.level || a.id - b.id).slice(0, 10).reduce((sum, x) => sum + x.id, 0),
  () => { let sum = 0; for (const x of all) if (x.id > 10) sum += x.level; return sum },
  () => all.find(x => x.id === 5000).level,
]
globalThis.run = (i) => ask[i]()";

    static double Best(int rounds, Action what)
    {
        double best = double.MaxValue;
        for (int i = 0; i < rounds; i++)
        {
            long t = Stopwatch.GetTimestamp();
            what();
            best = Math.Min(best, (Stopwatch.GetTimestamp() - t) * 1e6 / Stopwatch.Frequency);
        }
        return best;
    }

    public static void All(Module own, Func<ISqlite, ScriptHost> start, Func<ISqlite, int, ISqlite> fill)
    {
        var said = new object[names.Length];
        foreach (string where in new[] { "in C", "our own", "the script alone" })
        {
            ISqlite game = fill(
                where == "our own" ? new OwnSqlite(Sqlite.Open(own)) : (ISqlite)new GameSqlite(":memory:"),
                Heroes
            );
            ScriptHost scripts = start(game);
            scripts.Run(where == "the script alone" ? Alone : WithSql, "times");
            if (where != "the script alone")
                Console.WriteLine(
                    where
                        + ", the ten best from C#: "
                        + Best(30, () => game.Rows(Search, new object[] { 10L }, (n, r) => true)).ToString("0")
                        + " us"
                );
            for (int i = 0; i < (where == "the script alone" ? 3 : names.Length); i++)
            {
                object got = scripts.Call("run", i);
                if (said[i] != null && !said[i].Equals(got))
                    throw new InvalidOperationException(
                        where + ", " + names[i] + ": " + got + ", and before " + said[i]
                    );
                said[i] = got;
                int k = i;
                Console.WriteLine(
                    where + ", " + names[i] + ": " + Best(30, () => scripts.Call("run", k)).ToString("0") + " us"
                );
            }
        }
    }
}
