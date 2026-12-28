// sql.dll ENGINES SQLITE3.wasm PLUGIN.wasm [time]: what docs/sql.md says of db.rows and db.execute, in JavaScript, Lua, Python when it is there, and in a plugin in Rust, over the SQLite of the system (LD_LIBRARY_PATH chooses it) and over our own. Both have to give the same.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using WasmCore;
using WasmCore.Samples;

static class Program
{
    static int good,
        wrong;
    static byte[] plugin;
    static Module quickjs,
        lua,
        python,
        own;

    static void Is(string what, object got, object want)
    {
        if (Equals(got + "", want + ""))
        {
            good++;
            return;
        }
        wrong++;
        Console.WriteLine("WRONG " + what + ": got " + got + ", want " + want);
    }

    static string End(Func<object> what)
    {
        try
        {
            return Show(what());
        }
        catch (Exception e)
        {
            return e.Message.Split('\n')[0];
        }
    }

    static string Show(object x)
    {
        return x is object[] list ? "[" + string.Join(", ", list.Select(Show)) + "]"
            : x is byte[] bytes ? BitConverter.ToString(bytes)
            : x is IDictionary<string, object> d
                ? "{" + string.Join(", ", d.Select(e => e.Key + ": " + Show(e.Value))) + "}"
            : x + (x is long ? "L" : "");
    }

    static readonly object[] none = new object[0];

    static ScriptHost Start(Module engine, ISqlite game, bool writes = true)
    {
        ScriptHost scripts = new ScriptHost().Give(new Sql(game) { MostChanges = writes ? 100 : 0 });
        var one = new Instance(
            engine,
            scripts.AddTo(new Imports()),
            new Store(new Limits { Fuel = 2000000000, Bytes = 64 << 20 })
        );
        // Python comes started.
        if (engine != python)
            one.Call("_initialize");
        scripts.First(one);
        return scripts;
    }

    static ISqlite Fill(ISqlite game, int heroes = 20)
    {
        game.Execute("CREATE TABLE hero(id INTEGER PRIMARY KEY, name TEXT, level INTEGER, luck REAL, face BLOB)", none);
        game.Execute("BEGIN", none);
        for (int i = 1; i <= heroes; i++)
            game.Execute(
                "INSERT INTO hero(name, level, luck, face) VALUES(?, ?, ?, ?)",
                new object[]
                {
                    "hero " + i,
                    (long)(i * 7919 % 100),
                    i * 0.25,
                    i % 2 == 0 ? new byte[] { 0, (byte)i } : null,
                }
            );
        game.Execute("COMMIT", none);
        return game;
    }

    static int Main(string[] a)
    {
#if GUEST_FILES
        if (a[0] == "files")
        {
            WasmCore.Generated.GuestFiles.Write(a[1]);
            return 0;
        }
#endif
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        quickjs = new Module(File.ReadAllBytes(Path.Combine(a[0], "quickjs.wasm")));
        lua = new Module(File.ReadAllBytes(Path.Combine(a[0], "lua.wasm")));
        // test/Guests/python.sh puts it there.
        string third = Path.Combine(Environment.GetEnvironmentVariable("PYTHON") ?? "", "python.wasm");
        python = File.Exists(third) ? new Module(File.ReadAllBytes(third)) : null;
        own = new Module(File.ReadAllBytes(a[1]));
        plugin = File.ReadAllBytes(a[2]);
        if (a.Length > 3)
        {
            Times.All(own, game => Start(quickjs, game), Fill);
            return 0;
        }
        foreach (
            (string name, Func<ISqlite> make) in new (string, Func<ISqlite>)[]
            {
                ("the system's", () => new GameSqlite(":memory:")),
                ("our own", () => new OwnSqlite(Sqlite.Open(own))),
            }
        )
        {
            var version = Start(quickjs, make()).Run("db.version", "v");
            Console.WriteLine(name + " is " + version);
            JavaScript(name, make);
            LuaToo(name, make);
            PythonToo(name, make);
            Compiled(name, make);
        }
        Endless();
        Console.WriteLine("sql: " + good + " right, " + wrong + " wrong");
        return wrong > 0 ? 1 : 0;
    }

    static void JavaScript(string name, Func<ISqlite> make)
    {
        ISqlite game = Fill(make());
        ScriptHost scripts = Start(quickjs, game);
        Action<string, string> says = (script, want) =>
            Is(name + ", " + script, End(() => scripts.Run(script, "s")), want);
        // The line of the page.
        says(
            "db.rows('SELECT id, level FROM hero WHERE level > ? ORDER BY level DESC', 80)",
            "[{id: 5, level: 95}, {id: 10, level: 90}, {id: 15, level: 85}]"
        );
        says("db.rows('SELECT name FROM hero WHERE level > 1000')", "[]");
        // Each kind there and back.
        says(
            "db.rows('SELECT ? AS a, ? AS b, ? AS c, ? AS d, ? AS e, ? AS f', null, 5, 0.5, 'größt ⚔', new Uint8Array([0, 255]), true)",
            "[{a: , b: 5, c: 0.5, d: größt ⚔, e: 00-FF, f: 1}]"
        );
        says(
            "db.rows('SELECT typeof(?) AS a, typeof(?) AS b, typeof(?) AS c, typeof(?) AS d, typeof(?) AS e, typeof(?) AS f, typeof(?) AS g', null, 5, 0.5, '', new Uint8Array(0), 1e300, -0)[0]",
            "{a: null, b: integer, c: real, d: text, e: blob, f: real, g: integer}"
        );
        // 64 bits: a number as far as it is exact, and then a bigint.
        says("typeof db.rows('SELECT 9007199254740991 AS a')[0].a", "number");
        says("db.rows('SELECT 9007199254740993 AS a')[0].a", "9007199254740993L");
        says("db.rows('SELECT ? AS a', -9223372036854775808n)[0].a", "-9223372036854775808L");
        says("db.rows('SELECT ? AS a', 9223372036854775807n)[0].a - 9223372036854775806n", "1L");
        says("db.rows('SELECT max(id) AS a, 1 AS a, count(*) FROM hero')[0]", "{a: 1, count(*): 20}");
        Func<string, string> error = script =>
        {
            string said = End(() => scripts.Run(script, "s"));
            return said.Substring(said.IndexOf(": ", StringComparison.Ordinal) + 2);
        };
        Action<string, string> fails = (script, want) => Is(name + ", " + script, error(script), want);
        fails(
            "db.rows('SELECT ?')",
            name == "our own"
                ? "Error: the statement has 1 places for values, and got 0"
                : "Error: the SQL has 1 question marks, and got 0 values"
        );
        fails("db.rows('SELECT * FROM nobody')", "Error: no such table: nobody");
        fails(
            "db.rows('SELECT 9223372036854775808n', 1n << 63n)",
            "RangeError: a BigInt for the game has more than 64 bits"
        );

        fails("db.rows('SELECT ?', NaN)", "Error: SQL has no NaN and no Infinity");
        fails("db.rows('SELECT ?', 1 / 0)", "Error: SQL has no NaN and no Infinity");
        foreach (string bad in new[] { "[1]", "({})", "db" })
            fails(
                "db.rows('SELECT ?', " + bad + ")",
                "Error: SQL takes null, numbers, texts, true, false and bytes, and no lists or objects"
            );
        // A name that is not there, such as hero.lvl, does not become null.
        fails(
            "db.rows('SELECT ? IS NULL', undefined)",
            name == "our own"
                ? "Error: the statement has 1 places for values, and got 0"
                : "Error: the SQL has 1 question marks, and got 0 values"
        );
        // Nothing is written by reading, in whatever clothes.
        foreach (
            string write in new[]
            {
                "DELETE FROM hero",
                "/* SELECT */ DELETE FROM hero",
                "PRAGMA query_only = 0",
                "ATTACH 'x' AS x",
                "",
                ";DELETE FROM hero",
            }
        )
            fails("db.rows(`" + write + "`)", "Error: SQL begins with SELECT, WITH, VALUES here");
        foreach (
            string two in new[]
            {
                "SELECT 1; DELETE FROM hero",
                "SELECT ';' /* ; */; DELETE FROM hero",
                "SELECT 1 AS [a'b]; DELETE FROM hero --'",
                "SELECT 1 -- '\\n; DELETE FROM hero",
                "SELECT 'it''s'; DELETE FROM hero",
                "SELECT \\\"a;b\\\"; PRAGMA query_only = 0",
            }
        )
            fails("db.rows(\"" + two + "\")", "Error: one statement at a time");
        fails("db.rows('SELECT 1\\0; DELETE FROM hero')", "Error: a zero in SQL");
        fails("db.rows('WITH a AS (SELECT 1) DELETE FROM hero')", "Error: attempt to write a readonly database");
        says("db.rows(' -- a comment\\n/* ; */ sElEcT \\';\\' AS a, 1 AS \"id;\"; -- the end').length", "1");
        says("db.rows(\"VALUES(1, 'a;b')\")", "[{column1: 1, column2: a;b}]");
        says("db.rows(\"SELECT name FROM pragma_table_info('hero') LIMIT 1\")", "[{name: id}]");
        // Pragmas that change something are no tables.
        fails(
            "db.rows('SELECT * FROM pragma_query_only(0)')",
            "Error: too many arguments on pragma_query_only() - max 0"
        );
        Is(name + ", all are there", Count(game, "hero"), 20);
        Is(name + ", the game writes behind a reader", game.Execute("UPDATE hero SET level = level", none), 20);

        // As much as fits, or an error.
        says(
            "db.rows('WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n LIMIT 1000) SELECT i FROM n').length",
            "1000"
        );
        fails(
            "db.rows('WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT i FROM n')",
            "Error: more than 1000 rows: write LIMIT"
        );
        fails(
            "db.rows('SELECT zeroblob(300000) AS a')",
            "Error: the rows take more than 262144 bytes: ask for fewer columns or rows"
        );
        Is(name + ", and it goes on", End(() => scripts.Run("db.rows('SELECT 1 AS a')", "s")), "[{a: 1}]");

        // Writing.
        says("db.execute('UPDATE hero SET level = level + 1 WHERE id < ?', 4)", "3");
        says("db.execute('INSERT INTO hero(name) VALUES(?)', 'Ada')", "1");
        says("db.execute('WITH a AS (SELECT 21 AS i) DELETE FROM hero WHERE id IN a')", "1");
        fails("db.execute('INSERT INTO hero(id) VALUES(1)')", "Error: UNIQUE constraint failed: hero.id");
        foreach (
            string not in new[]
            {
                "DROP TABLE hero",
                "BEGIN",
                "COMMIT",
                "PRAGMA user_version = 5",
                "CREATE TABLE a(b)",
                "SELECT 1",
                "VACUUM",
                "SAVEPOINT a",
            }
        )
            fails("db.execute('" + not + "')", "Error: SQL begins with INSERT, UPDATE, DELETE, REPLACE, WITH here");
        fails("db.execute('DELETE FROM hero; COMMIT')", "Error: one statement at a time");
        for (int i = 0; i < 100; i++)
            game.Execute("INSERT INTO hero(name) VALUES('more')", none);
        fails("db.execute('DELETE FROM hero')", "Error: it changes 120 rows, and 100 are allowed. Is a WHERE missing?");
        Is(name + ", nothing went", Count(game, "hero"), 120);
        // The game is in the middle of a transaction, and stays there.
        game.Execute("BEGIN", none);
        says("db.execute('DELETE FROM hero WHERE id = 1')", "1");
        fails("db.execute('DELETE FROM hero')", "Error: it changes 119 rows, and 100 are allowed. Is a WHERE missing?");
        game.Execute("ROLLBACK", none);
        Is(name + ", the game takes all back", Count(game, "hero"), 120);
        // None is open.
        game.Execute("BEGIN", none);
        game.Execute("COMMIT", none);

        // A script that may only read.
        ScriptHost reads = Start(quickjs, game, false);
        Is(
            name + ", no writing",
            End(() => reads.Run("db.execute('DELETE FROM hero WHERE id = 1')", "s"))
                .Contains("this game lets guests only read its database"),
            true
        );
    }

    static object Count(ISqlite game, string table)
    {
        object got = null;
        game.Rows("SELECT count(*) FROM " + table, none, (names, row) => (got = row[0]) == null);
        return got;
    }

    static void LuaToo(string name, Func<ISqlite> make)
    {
        ScriptHost scripts = Start(lua, Fill(make()));
        Action<string, string> says = (script, want) =>
            Is(name + ", Lua, " + script, End(() => scripts.Run(script, "s")), want);
        says(
            "local r = db.rows('SELECT id, level FROM hero WHERE level > ? ORDER BY level DESC', 80) return #r .. ' ' .. r[1].id .. ' ' .. r[3].level",
            "3 5 85"
        );
        says(
            "local r = db.rows('SELECT ? AS a, ? AS b, ? AS c, ? AS d, ? AS e, ? AS f', nil, 5, 0.5, 'größt', '', true)[1] return tostring(r.a) .. r.b .. r.c .. r.d .. r.e .. r.f",
            "nil50.5größt1"
        );
        // Lua has bytes and texts in one, and gives them as text.
        says("return #db.rows(\"SELECT x'00ff' AS a\")[1].a", "2L");
        says("return db.rows('SELECT ? AS a', math.maxinteger)[1].a", "9223372036854775807L");
        says("return db.execute('UPDATE hero SET level = 1 WHERE id = ?', 2)", "1L");
        says("return db.version > 3000000", "True");
        Is(
            name + ", Lua, a table",
            End(() => scripts.Run("db.rows('SELECT ?', {})", "s"))
                .Contains("SQL takes null, numbers, texts, true, false and bytes, and no lists or objects"),
            true
        );
    }

    static void PythonToo(string name, Func<ISqlite> make)
    {
        if (python == null)
        {
            Console.WriteLine("LEFT OUT Python: WITH_PYTHON=1 test/Guests/python.sh FOLDER builds it");
            return;
        }
        ScriptHost scripts = Start(python, Fill(make()));
        Action<string, string> says = (script, want) =>
            Is(name + ", Python, " + script, End(() => scripts.Run(script, "s")), want);
        says(
            "[(r['id'], r['level']) for r in db.rows('SELECT id, level FROM hero WHERE level > ? ORDER BY level DESC', 80)]",
            "[[5L, 95L], [10L, 90L], [15L, 85L]]"
        );
        says(
            "db.rows('SELECT ? AS a, ? AS b, ? AS c, ? AS d, ? AS e, ? AS f', None, 2**60, 0.5, 'größt', b'\\0\\xff', True)",
            "[{a: , b: 1152921504606846976L, c: 0.5, d: größt, e: 00-FF, f: 1L}]"
        );
        says("db.execute('UPDATE hero SET level = 1 WHERE id = ?', 2)", "1L");
        Is(
            name + ", Python, an error",
            End(() => scripts.Run("db.rows('SELECT * FROM nobody')", "s")).Contains("no such table: nobody"),
            true
        );
    }

    // The same with types: rust/src/lib.rs says the line of what is wrong.
    static void Compiled(string name, Func<ISqlite> make)
    {
        foreach (string function in new[] { "reads", "writes" })
        {
            ISqlite game = Fill(make());
            var one = new Instance(
                new Module(plugin),
                new Sql(game) { MostChanges = function == "writes" ? 5 : 0 }.AddTo(new Imports()),
                new Store(new Limits { Fuel = 100000000 })
            );
            Is(name + ", a plugin " + function, one.Call(function), 0);
        }
    }

    // A query without an end. In C it stops when the wrapper has a brake; ours stops at the fuel of its store.
    static void Endless()
    {
        const string forever =
            "db.rows('WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT count(*) FROM n')";
        var game = new GameSqlite(":memory:") { MostSteps = 1000000 };
        ScriptHost scripts = Start(quickjs, Fill(game));
        Is("without an end", End(() => scripts.Run(forever, "s")), "s:1:3: Error: interrupted");
        // One value may not take the memory of the phone.
        Is(
            "a large value",
            End(() => scripts.Run("db.rows('SELECT zeroblob(500000000) AS a')", "s")),
            "s:1:3: Error: string or blob too big"
        );
        Is("the next one runs", End(() => scripts.Run("db.rows('SELECT count(*) AS n FROM hero')", "s")), "[{n: 20}]");
        Is("and the game writes", game.Execute("UPDATE hero SET level = 1", none), 20);
        scripts = Start(
            quickjs,
            Fill(new OwnSqlite(Sqlite.Open(own, limits: new Limits { Fuel = 50000000, Bytes = 32 << 20 })))
        );
        Is(
            "without an end, our own",
            End(() => scripts.Run(forever, "s")),
            "s:1:3: Error: out of fuel: more steps than Limits.Fuel. An endless loop?"
        );
        Is(
            "our own is over",
            End(() => scripts.Run("db.rows('SELECT 1')", "s")).Contains("this database cannot go on. Open it again"),
            true
        );
    }
}
