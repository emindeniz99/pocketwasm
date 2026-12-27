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

`sqlite` is `new Module(bytes)` and serves many databases. `files` is a `Services` with a folder, in Unity with [the tick *Files for programs*](../../unity/settings.md#files-of-a-program); with *Tiny* write the bytes with C# of your own. Its `WriteFile` leaves the old file or the new one, also when the battery ends in the middle. The bytes are an ordinary SQLite file, so any tool opens them.

- What SQLite finds wrong is a `SqliteException` with its message and number. The database goes on.
- With `Limits` a query that does not end stops in a `WasmTrap`. That database is lost then: open it again from what you saved.
- One thread at a time.

`OpenFile` works on a file directly and writes only what changed, so nothing has to be saved whole. It needs `build.sh`'s module and [plugins/wasi](../../plugins/wasi/README.md). It opens the file without SQLite's own locks (`unix-none`): on WASI they are a folder `NAME.lock`, which stays when the system ends the app, and then the database is locked for ever. `Services` lets no second one into the folder anyway. It sets `locking_mode = EXCLUSIVE`; without that SQLite makes and removes a folder for each statement, a hundred times slower.

| ms | x64, `-O3`, shared cloud machine, one run | Moto G Play 2024 |
|---|---:|---:|
| read and check the module, once | 18 | 33 |
| open | 3.2 | 15.5 |
| write 10,000 rows in one transaction | 169 | 496 |
| 1,000 lookups by number | 14.7 | 53 |
| save 262 KB, on the phone 410 KB | 0.9 | 1.4 |
| open them again | 8.5 | 24 |

A list of items or a saved game suits it. **In a frame of that phone** five lookups by number take 0.7 ms and one changed row 1.3, so a few of them fit, and a search through 10,000 rows with 16 ms does not. Run each statement once while the game loads. In a file (`OpenFile`) each change that stands alone costs 0.7 ms more and the rest the same, so it is the better choice for all but tiny databases. [All numbers of the phone](../../docs/research/2026-12-26-what-a-frame-holds.md), [how it compares](../../docs/research/2026-12-26-sqlite.md).

`./run.sh` runs all of it with 51 checks, `IL2CPP=1 ./run.sh` as an IL2CPP program. The database in a file needs wasi-sdk, and the script says when it left that out.
