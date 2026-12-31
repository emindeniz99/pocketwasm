// A game's items in SQLite: sqlite.dll SQLITE3.wasm OURS.wasm WASI.wasm FILES.wasm FOLDER. First how a game uses it, then its corners. Ends with 1 when something is wrong.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using PocketWasm;
using PocketWasm.Samples;

static class Program
{
    static int good,
        wrong;

    // plugins/files: names, folders and open files.
    static Module system;

    static void Is(string what, object got, object want)
    {
        if (Equals(got, want))
        {
            good++;
            return;
        }
        wrong++;
        Console.WriteLine("WRONG " + what + ": got " + got + ", want " + want);
    }

    static string End(Action what)
    {
        try
        {
            what();
            return "nothing";
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message;
        }
    }

    static string Show(List<object[]> rows)
    {
        return string.Join("; ", rows.ConvertAll(r => string.Join(" ", Array.ConvertAll(r, x => x ?? "null"))));
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var sqlite = new Module(File.ReadAllBytes(a[0]));
        system = new Module(File.ReadAllBytes(a[3]));
        Game(sqlite, a[4]);
        Corners(sqlite);
        Stopped(sqlite);
        if (a[1] != "none")
            InFile(
                new Module(File.ReadAllBytes(a[1])),
                new Module(File.ReadAllBytes(a[2])),
                Path.Combine(a[4], "file")
            );
        Time(sqlite);
        Console.WriteLine("sqlite: " + good + " right, " + wrong + " wrong");
        return wrong > 0 ? 1 : 0;
    }

    // What a game does: one safe file with a database in it.
    static void Game(Module sqlite, string folder)
    {
        folder = Path.Combine(folder, "saved");
        Directory.CreateDirectory(folder);
        var files = new Services { Files = system, Folder = folder };
        using (Sqlite db = Sqlite.Open(sqlite))
        {
            db.Run(
                "CREATE TABLE item(id INTEGER PRIMARY KEY, name TEXT NOT NULL, power REAL, picture BLOB); -- the player's bag\n CREATE INDEX by_name ON item(name);"
            );
            db.Together(() =>
            {
                using (Statement add = db.Prepare("INSERT INTO item(name, power, picture) VALUES(?, ?, ?)"))
                {
                    add.Run("größtes Schwert ⚔", 12.5, new byte[] { 1, 0, 255 });
                    add.Run("Trank", null, new byte[0]);
                    add.Run("Schild", 7, null);
                }
            });
            Is("the last id", db.LastId, 3L);
            db.Run("UPDATE item SET power = power * 2 WHERE power > ?", 5);
            Is("two changes", db.Changes, 2);
            files.WriteFile("game.db", db.Save());
        }
        files.Close();

        using (Sqlite db = Sqlite.Open(sqlite, files.ReadFile("game.db")))
        {
            using (Statement all = db.Prepare("SELECT id, name, power, picture FROM item ORDER BY id"))
            {
                Is("the first row", all.Next(), true);
                Is("its number", all.Int(0), 1);
                Is("its text", all.Text(1), "größtes Schwert ⚔");
                Is("its power", all.Double(2), 25.0);
                Is("its bytes", BitConverter.ToString(all.Bytes(3)), "01-00-FF");
                Is("the name of a column", all.Name(2) + all.Columns, "power4");
                Is("the second row", all.Next() && all.IsNull(2), true);
                Is("no bytes are not null", all.Bytes(3).Length, 0);
                Is("the third row, and then no more", all.Next() && all.Bytes(3) == null && !all.Next(), true);
            }
            using (Statement large = db.Prepare("SELECT -5000000000, 5000000000, -2147483648"))
            {
                string ends = "";
                large.Next();
                for (int i = 0; i < 2; i++)
                    try
                    {
                        ends += large.Int(i);
                    }
                    catch (OverflowException)
                    {
                        ends += "no ";
                    }
                Is("a number that is no int", ends + large.Int(2), "no no -2147483648");
            }
            Is("one value", db.Value("SELECT count(*) FROM item WHERE name LIKE ?", "%ch%"), 2L);
            // It can grow after it came from bytes.
            db.Together(() =>
            {
                for (int i = 0; i < 2000; i++)
                    db.Run("INSERT INTO item(name) VALUES(?)", "arrow " + i);
            });
            Is("2,000 more", db.Value("SELECT count(*) FROM item"), 2003L);
            Is("the database is whole", db.Value("PRAGMA integrity_check"), "ok");
        }
        files.Close();
    }

    static void Corners(Module sqlite)
    {
        using (Sqlite db = Sqlite.Open(sqlite, hoursEast: 5.5))
        {
            db.Run("CREATE TABLE t(a UNIQUE, b)");
            Is(
                "a row",
                Show(db.Rows("SELECT ?, ?, ?, ?, ?", long.MinValue, 1.5f, true, "", null)),
                "-9223372036854775808 1.5 1  null"
            );
            Is("text with a 0 in it", ((string)db.Value("SELECT ?", "a\0b")).Length, 3);
            Is("not a number", db.Value("SELECT ?", double.NaN), null);
            Is("the largest number", db.Value("SELECT ?", double.MaxValue), double.MaxValue);
            db.Run("INSERT INTO t VALUES(1, 'one')");
            Is(
                "a row twice",
                End(() => db.Run("INSERT INTO t VALUES(?, ?)", 1, 2)),
                "SqliteException: UNIQUE constraint failed: t.a"
            );
            Is("no SQL", End(() => db.Run("SELEC 1")), "SqliteException: near \"SELEC\": syntax error");
            Is("no table", End(() => db.Rows("SELECT * FROM gone")), "SqliteException: no such table: gone");
            Is(
                "too few values",
                End(() => db.Run("INSERT INTO t VALUES(?, ?)", 1)),
                "ArgumentException: the statement has 2 places for values, and got 1"
            );
            Is(
                "a kind that SQLite does not have",
                End(() => db.Value("SELECT ?", 'c')).StartsWith("ArgumentException: SQLite has no Char"),
                true
            );
            Is(
                "a column that is not there",
                End(() =>
                    {
                        using (Statement s = db.Prepare("SELECT 1"))
                            if (s.Next())
                                s.Long(1);
                    })
                    .StartsWith("ArgumentOutOfRange"),
                true
            );
            Is("nothing to prepare", End(() => db.Prepare("-- only words")).StartsWith("ArgumentException"), true);
            Is("nothing to run", End(() => db.Run("  ; -- only words\n;")), "nothing");
            Is(
                "all or nothing",
                End(() =>
                    db.Together(() =>
                    {
                        db.Run("DELETE FROM t");
                        throw new FormatException("the game says no");
                    })
                ),
                "FormatException: the game says no"
            );
            Is(
                "a whole transaction that fails",
                End(() =>
                    db.Together(() =>
                    {
                        db.Run("DELETE FROM t");
                        db.Run("INSERT OR ROLLBACK INTO t VALUES(1, 1), (1, 2)");
                    })
                ),
                "SqliteException: UNIQUE constraint failed: t.a"
            );
            Is("the row is there still", Show(db.Rows("SELECT * FROM t")), "1 one");
            Is(
                "a rule in SQL",
                Show(
                    db.Rows(
                        "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 5) SELECT sum(i), group_concat(i, '-') FROM n"
                    )
                ),
                "15 1-2-3-4-5"
            );
            Is("JSON", db.Value("SELECT json_extract(?, '$.a[1]')", "{\"a\":[1,22]}"), 22L);
            Is("the time of the game", db.Value("SELECT datetime(0, 'unixepoch', 'localtime')"), "1970-01-01 05:30:00");
            Is("the year", Convert.ToInt32(db.Value("SELECT strftime('%Y', 'now')")) == DateTime.UtcNow.Year, true);
            string big = new string('x', 9000000);
            Is("more memory than it began with", ((string)db.Value("SELECT ? || 'y'", big)).Length, 9000001);
            Is(
                "a file that is not there",
                End(() => db.Run("ATTACH '/x/y.db' AS other")).StartsWith("SqliteException: unable to open database"),
                true
            );
        }
        Is(
            "bytes that are no database",
            End(() => Sqlite.Open(sqlite, new byte[5000])).StartsWith("SqliteException"),
            true
        );
        byte[] saved;
        using (Sqlite db = Sqlite.Open(sqlite))
        {
            Is("an empty one is one page", db.Save().Length, 8192);
            db.Run("CREATE TABLE t(a); INSERT INTO t VALUES(5)");
            saved = db.Save();
        }
        // A file that was cut or changed ends in an error, or gives rows. It never ends in anything else.
        var random = new Random(1);
        string others = "";
        for (int i = 0; i < 300; i++)
        {
            byte[] damaged = (byte[])saved.Clone();
            for (int k = 0; k < 1 + i % 8; k++)
                damaged[random.Next(i % 2 == 0 ? 200 : damaged.Length)] = (byte)random.Next(256);
            if (i % 5 == 0)
                Array.Resize(ref damaged, random.Next(1, damaged.Length));
            string end = End(() =>
            {
                using (Sqlite db = Sqlite.Open(sqlite, damaged))
                    db.Rows("SELECT * FROM t");
            });
            if (end != "nothing" && !end.StartsWith("SqliteException"))
                others += end + "\n";
        }
        Is("300 damaged databases", others, "");
    }

    // A statement without an end stops at the fuel, and the game goes on from what it saved.
    static void Stopped(Module sqlite)
    {
        var limits = new Limits { Fuel = 20000000, Bytes = 32 << 20 };
        using (Sqlite db = Sqlite.Open(sqlite, limits: limits))
        {
            db.Run("CREATE TABLE t(a); INSERT INTO t VALUES(5)");
            byte[] saved = db.Save();
            Is(
                "a query without an end",
                End(() =>
                        db.Value(
                            "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT count(*) FROM n"
                        )
                    )
                    .StartsWith("WasmTrap: out of fuel"),
                true
            );
            Is(
                "then it says so",
                End(() => db.Value("SELECT 1")).StartsWith("InvalidOperationException: a statement was stopped"),
                true
            );
            using (Sqlite again = Sqlite.Open(sqlite, saved, limits))
            {
                Is("from what was saved", again.Value("SELECT a FROM t"), 5L);
                Is(
                    "more than its memory",
                    End(() => again.Value("SELECT zeroblob(100000000)")),
                    "SqliteException: out of memory"
                );
                Is("and it goes on", again.Value("SELECT a FROM t"), 5L);
            }
        }
    }

    static void InFile(Module sqlite, Module wasi, string folder)
    {
        Directory.CreateDirectory(folder);
        for (int start = 0; start < 2; start++)
        {
            var services = new Services { Files = system, Folder = folder };
            using (Sqlite db = Sqlite.OpenFile(sqlite, wasi, services, "game.db"))
            {
                if (start == 0)
                    db.Run("CREATE TABLE item(id INTEGER PRIMARY KEY, name TEXT)");
                db.Together(() =>
                {
                    for (int i = 0; i < 500; i++)
                        db.Run("INSERT INTO item(name) VALUES(?)", "sword " + i);
                });
                for (int i = 0; i < 10; i++)
                    db.Run("INSERT INTO item(name) VALUES(?)", "each by itself " + i);
                Is("rows after start " + start, db.Value("SELECT count(*) FROM item"), 510L * (start + 1));
                Is("the game has the file for itself", db.Value("PRAGMA locking_mode"), "exclusive");
                Is("the file is whole", db.Value("PRAGMA integrity_check"), "ok");
                Is(
                    "its bytes",
                    db.Save().Length,
                    (int)(long)db.Value("SELECT page_count * page_size FROM pragma_page_count, pragma_page_size")
                );
            }
        }
    }

    static void Time(Module sqlite)
    {
        var watch = Stopwatch.StartNew();
        Action<string> took = what =>
        {
            Console.WriteLine(what.PadRight(40) + watch.Elapsed.TotalMilliseconds.ToString("0.0").PadLeft(8) + " ms");
            watch.Restart();
        };
        using (Sqlite db = Sqlite.Open(sqlite))
        {
            took("open");
            db.Run("CREATE TABLE item(id INTEGER PRIMARY KEY, name TEXT, power REAL)");
            db.Together(() =>
            {
                using (Statement add = db.Prepare("INSERT INTO item(name, power) VALUES(?, ?)"))
                    for (int i = 0; i < 10000; i++)
                        add.Run("sword " + i * 7919 % 10007, i * 0.5);
            });
            took("10,000 rows in one transaction");
            double sum = 0;
            using (Statement one = db.Prepare("SELECT power FROM item WHERE id = ?"))
                for (int i = 0; i < 1000; i++)
                    if (one.Bind(i * 37 % 10000 + 1).Next())
                        sum += one.Double(0);
            took("1,000 lookups by number");
            byte[] bytes = db.Save();
            took("save " + bytes.Length / 1000 + " KB");
            using (Sqlite again = Sqlite.Open(sqlite, bytes))
                took("open them again");
        }
    }
}
