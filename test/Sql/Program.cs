// sql.dll QUICKJS.wasm SQLITE3.wasm PAGE.js: what docs/sql.md says of its class.
using System;
using System.IO;
using PocketWasm;
using PocketWasm.Samples;

static class Program
{
    static int good,
        wrong;

    static int Main(string[] a)
    {
        using (Sqlite db = Sqlite.Open(new Module(File.ReadAllBytes(a[1]))))
        {
            db.Run("CREATE TABLE hero(id INTEGER PRIMARY KEY, name TEXT, level INTEGER, luck REAL)");
            for (int i = 1; i <= 20; i++)
                db.Run("INSERT INTO hero(name, level, luck) VALUES(?, ?, ?)", "hero " + i, i * 5, i * 0.25);
            var scripts = new ScriptHost().Add(new Database(db));
            var engine = new Instance(new Module(File.ReadAllBytes(a[0])), scripts.AddTo(new Imports()));
            engine.Call("_initialize");
            scripts.Start(engine);
            Action<string, string> says = (script, want) =>
            {
                string got;
                try
                {
                    got = scripts.Run(script, "s") + "";
                }
                catch (ScriptError e)
                {
                    got = e.Message.Substring(e.Message.IndexOf(": ", StringComparison.Ordinal) + 2);
                }
                if (got == want)
                    good++;
                else
                {
                    wrong++;
                    Console.WriteLine("WRONG " + script + ": got " + got + ", want " + want);
                }
            };
            scripts.Run(File.ReadAllText(a[2]), "page");
            says(
                "JSON.stringify(heroes.slice(0, 2)) + heroes.length",
                "[{\"id\":20,\"level\":100},{\"id\":19,\"level\":95}]10"
            );
            says("db.rows('SELECT 1 WHERE 0', [])", "[]");
            says(
                "db.rows(\"SELECT null AS a, 0.5 AS b, 9007199254740993 AS c, 9e999 AS d\", [])",
                "[{\"a\":null,\"b\":0.5,\"c\":\"9007199254740993\",\"d\":\"Infinity\"}]"
            );
            says("JSON.parse(db.rows('SELECT ? AS a', ['\"\\\\\\n\\u0001ü']))[0].a === '\"\\\\\\n\\u0001ü'", "True");
            says("db.rows(' with a AS (SELECT 1 AS n) SELECT n FROM a', [])", "[{\"n\":1}]");
            foreach (
                string no in new[]
                {
                    "DELETE FROM hero",
                    "BEGIN",
                    "PRAGMA query_only = 0",
                    "SELECT 1; DELETE FROM hero",
                    "SELECT 1\\0",
                    "",
                }
            )
                says("db.rows('" + no + "', [])", "Error: one SELECT or WITH, without a ;");
            says("db.rows('WITH a AS (SELECT 1) DELETE FROM hero', [])", "Error: attempt to write a readonly database");
            says("db.rows('SELECT * FROM nobody', [])", "Error: no such table: nobody");
            says("db.rows('SELECT zeroblob(3) AS a', [])", "Error: bytes: write hex(...)");
            says(
                "db.rows('WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT i FROM n', [])",
                "Error: too many rows: write LIMIT"
            );
            // The game writes again after each of them.
            db.Run("DELETE FROM hero WHERE id = 1");
            says("db.rows('SELECT count(*) AS n FROM hero', [])", "[{\"n\":19}]");
        }
        Console.WriteLine("sql: " + good + " right, " + wrong + " wrong");
        return wrong > 0 ? 1 : 0;
    }
}
