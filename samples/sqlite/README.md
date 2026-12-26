# SQLite in a game

`Sqlite.cs` is a database for C#. In memory it takes the file that sqlite.org publishes on npm, unchanged:

```csharp
Sqlite db = Sqlite.Open(sqlite, files.ReadFile("game.db"));   // null for a new one
db.Together(() =>
{
    using (Statement add = db.Prepare("INSERT INTO item(name, power) VALUES(?, ?)"))
        foreach (Item one in found)
            add.Run(one.Name, one.Power);
});
foreach (object[] row in db.Rows("SELECT name, power FROM item WHERE power > ?", 5))
    Show((string)row[0], (double)row[1]);
files.WriteFile("game.db", db.Save());
```

`sqlite` is `new Module(bytes)` and serves many databases. `files` is a `Services` with a folder; its `WriteFile` leaves the old file or the new one, also when the battery ends in the middle. The bytes are an ordinary SQLite file, so any tool opens them.

- What SQLite finds wrong is a `SqliteException` with its message and number. The database goes on.
- With `Limits` a query that does not end stops in a `WasmTrap`. That database is lost then: open it again from what you saved.
- One thread at a time.

`OpenFile` works on a file directly and writes only what changed, which pays when the database is too large to save whole. It needs `build.sh`'s module and [plugins/wasi](../../plugins/wasi/README.md). It sets `locking_mode = EXCLUSIVE`; without that SQLite makes and removes a folder for each statement, a hundred times slower.

| ms, IL2CPP code for x64 with `-O3`, shared cloud machine, one run | |
|---|---:|
| open | 3.2 |
| write 10,000 rows in one transaction | 169 |
| 1,000 lookups by number | 14.7 |
| save 262 KB | 0.9 |
| open them again | 8.5 |

A list of items or a saved game suits it. A query in each frame does not: [how it compares](../../docs/research/2026-12-26-sqlite.md).

`./run.sh` runs all of it with 51 checks, `IL2CPP=1 ./run.sh` as an IL2CPP program. The database in a file needs wasi-sdk, and the script says when it left that out.
