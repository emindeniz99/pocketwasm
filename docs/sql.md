# SQL for plugins and scripts

Your game has a database already? Then let events search in it:

```js
const rows = db.rows("SELECT id, level FROM hero WHERE level > ? ORDER BY level DESC", 10)
for (const hero of rows) game.log(`${hero.id} has level ${hero.level}`)
```

SQLite does the search, in C and at full speed, and the script only decides. **The ten best of 10,000 heroes take 0.5 ms this way, and 101 ms in the script itself.** [All times](#how-fast-it-is)

The idea is that of [sqlitehost](https://github.com/emindeniz99/sqlitehost), which runs whole scripts written in SQL. A game without a database takes [SQLite as a plugin](#a-game-without-sqlite), and scripts do not notice the difference.

## Build it in

1. In Unity tick *One class for all guests* in *Project Settings > WebAssembly*. In .NET do what [Turn it on](guests.md#turn-it-on) says.
2. Copy [`Sql.cs`](../unity/Samples/JavaScript/Sql.cs). In Unity it comes with the sample *JavaScript*, whose files you can take one by one. In .NET take out its first and its last line, which ask for Unity's tick.
3. Connect it to your SQLite: a class with the two methods of `ISqlite`. [Below](#connect-your-own) is one that you can copy.
4. Give it to scripts and plugins, under the name `db`:

```csharp
var sql = new Sql(new GameSqlite(path));    // guests read, and write nothing
var scripts = new ScriptHost().Give(game).Give(sql);
sql.AddTo(plugin.Imports);                  // for a compiled plugin
```

The file adds 9 KB, zipped, to a game that has scripts, and 18 when compiled plugins can use it too (IL2CPP, ARM64, `-Os`, stripping *High*). A game without them leaves that half out with `WASM_NO_GUEST_PLUGINS`.

Events of [tools/scripts](../tools/scripts/README.md), which the panel makes, take their functions by name and not from such a class. Give them one function for one question, such as `heroesAbove(level)`: whoever approves the event then reads what it can ask.

## What scripts have

| | |
|---|---|
| `db.rows(sql, ...values)` | a list of objects, one for each row, with the names of the columns. A value for each `?` |
| `db.execute(sql, ...values)` | how many rows it changed. An error until you [allow it](#let-them-write) |
| `db.version` | 3019003 for SQLite 3.19.3 |

Lua and Python have the same three, `db.rows("SELECT ...", 10)`. An error of SQLite is an error at that line of the script: `event:3:15: Error: no such table: heros`.

| In SQLite | In JavaScript |
|---|---|
| a whole number | a number up to 2^53, above that a bigint. Give a bigint for a large one: `db.rows("... id = ?", 9007199254740993n)` |
| a number with a point | a number. `10.0` goes there as the whole number 10, for JavaScript does not know the difference |
| text | text |
| bytes | `Uint8Array`. Lua gets a string, and what it gives is always text |
| null | `null`. In Lua the field is not there |
| `true`, `false` | go there as 1 and 0, and come back so |

`undefined` for the last `?` is an error, because the value is missing. In front of others it is null.

**Two columns with one name are one field,** so write `count(*) AS n`. Write each value as `?` and never into the text: a name with a `'` in it breaks the text, and one from a player can change what it asks for.

**A compiled plugin** wants types. So it calls `table` in place of `rows` and `change` in place of `execute`, and gives and gets `sql-values`: a text with a letter for each value, such as `"wt"`, and a list for each kind.

## What the class allows

- **Reading only.** The text has to begin with `SELECT`, `WITH` or `VALUES`, and has one statement. While it runs, SQLite itself refuses to write (`PRAGMA query_only`), so `WITH ... DELETE` ends in an error too. Your game writes as before.
- **1,000 rows and 256 KB for one answer,** `MostRows` and `MostBytes`. More is an error that says so. A shorter answer without a word would make a script count wrong.
- **Everything can be read.** All tables, also those with a mail address or a key. A script with `request` can send them away. Does something in there belong to nobody else? Then give guests a file of its own, or a view of the game in place of the whole.
- **Functions that your game gave SQLite** (`sqlite3_create_function`) can be called from SQL, also by guests.

## Let them write

`new Sql(game) { MostChanges = 100 }` allows `INSERT`, `UPDATE`, `DELETE` and `REPLACE`, one at a time.

**Think first of a method of your own.** `game.pay(30)` knows that nobody has less than nothing, and `UPDATE player SET gold = gold - 30` does not. The database is what your players have earned, and a guest that may write can change each row of each table. So can a mistake in it, and no update of the script brings the old rows back.

- A statement that changes more than `MostChanges` rows is taken back whole. That is the `UPDATE` that forgot its `WHERE`. Rows that a trigger or a foreign key changes are not counted.
- Tables, indexes, transactions and pragmas belong to the game. `DROP`, `CREATE`, `BEGIN` and `ATTACH` are errors.
- Two statements are two steps. When the app ends between them, only the first one has happened. What belongs together is a method of your game.
- To allow some tables only, ask SQLite: `sqlite3_set_authorizer` is called for each table and column that a statement wants. No check of the text can do that.

## A query that never ends

A few words are enough, and no limit of a script helps, for the script stands still while SQLite works:

```sql
WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT count(*) FROM n
```

**`Sql.cs` cannot stop this. Your wrapper can, or nobody can,** and then the game hangs until the player ends it. The one [below](#connect-your-own) has a brake: `sqlite3_progress_handler` ends a query after 10 million operations of SQLite. The script gets the error `interrupted`, and the next query runs.

- **Your wrapper gives you the connection of C?** `Handle` of sqlite-net is one. Then call `sqlite3_progress_handler` on it as the class below does.
- **It has only `sqlite3_interrupt`?** Call that from another thread when a second is over. In WebGL there is no other thread.
- **It has neither?** Give `db` only to scripts that you wrote and tried yourself.

The brake counts for one query. A script that asks a hundred slow ones in one frame waits for all of them, and its own `Fuel` counts nothing of that time. Set `MostSteps` for the slowest phone that you support, as low as your own queries allow.

One value can be as large as a gigabyte: `SELECT zeroblob(1000000000)`. The class below allows 10 MB, with `sqlite3_limit`.

## An old SQLite

The SQLite of the phone is as old as the phone: 3.19 on iOS 11, for one. A script asks `db.version` before it uses what is newer:

| Needs | |
|---|---|
| 3.24, `3024000` | `INSERT ... ON CONFLICT DO UPDATE` |
| 3.25, `3025000` | window functions: `rank() OVER (ORDER BY level DESC)` |
| 3.33, `3033000` | `UPDATE ... FROM` |
| 3.35, `3035000` | `RETURNING`, and `sqrt`, `ln` and others when they were compiled in |
| 3.38, `3038000` | JSON without a tick of who compiled it, `->` and `->>` |

What a build left out stands in `SELECT * FROM pragma_compile_options`. A game that brings its own SQLite has one version on all phones.

## Connect your own

This one calls SQLite as a library. It was tried with 3.19.3 and 3.45.1. On iOS add `libsqlite3.tbd` to the frameworks; Android has no SQLite for apps, so there the game brings one.

```csharp GameSqlite.cs
// GameSqlite.cs: SQLite as a library in C, which the game has. One connection.
using System;
using System.Runtime.InteropServices;
using System.Text;
using WasmCore.Samples;

public sealed class GameSqlite : ISqlite, IDisposable
{
#if UNITY_IOS && !UNITY_EDITOR
	const string Library = "__Internal";
#else
	const string Library = "sqlite3";
#endif
	const int Row = 100, Done = 101;
	static readonly IntPtr Copy = new IntPtr(-1); // SQLite takes a copy of a value
	static readonly Progress Stop = Ends;
	readonly IntPtr db;

	/// <summary>How many operations of SQLite one query of a guest may take. Ten million are some 0.1 seconds on a PC.</summary>
	public int MostSteps = 10000000;

	/// <summary>How many bytes one value or row may have, while a query runs.</summary>
	public int MostBytes = 10000000;

	public GameSqlite(string path)
	{
		// 6: read, write, and make the file when it is not there.
		int code = sqlite3_open_v2(Text(path), out db, 6, IntPtr.Zero);
		if (code != 0)
			throw Error();
	}

	public int Execute(string sql, object[] values)
	{
		Rows(sql, values, (names, row) => true);
		return sqlite3_changes(db);
	}

	public void Rows(string sql, object[] values, Func<string[], object[], bool> row)
	{
		byte[] text = Text(sql);
		if (sqlite3_prepare_v2(db, text, text.Length, out IntPtr query, IntPtr.Zero) != 0)
			throw Error();
		// A query that never ends stops here. It counts for each statement anew.
		sqlite3_progress_handler(db, MostSteps, Stop, IntPtr.Zero);
		int bytes = sqlite3_limit(db, 0, MostBytes);
		try
		{
			if (sqlite3_bind_parameter_count(query) != values.Length)
				throw new ArgumentException("the SQL has " + sqlite3_bind_parameter_count(query) + " question marks, and got " + values.Length + " values");
			for (int i = 0; i < values.Length; i++)
				if (Bind(query, i + 1, values[i]) != 0)
					throw Error();
			string[] names = null;
			int code;
			while ((code = sqlite3_step(query)) == Row)
			{
				if (names == null)
				{
					names = new string[sqlite3_column_count(query)];
					for (int i = 0; i < names.Length; i++)
						names[i] = Read(sqlite3_column_name(query, i), -1);
				}
				var cells = new object[names.Length];
				for (int i = 0; i < cells.Length; i++)
					cells[i] = Cell(query, i);
				if (!row(names, cells))
					return;
			}
			if (code != Done)
				throw Error();
		}
		finally
		{
			sqlite3_limit(db, 0, bytes);
			sqlite3_progress_handler(db, 0, null, IntPtr.Zero);
			sqlite3_finalize(query);
		}
	}

	static int Bind(IntPtr query, int i, object value)
	{
		switch (value)
		{
			case null: return sqlite3_bind_null(query, i);
			case long whole: return sqlite3_bind_int64(query, i, whole);
			case double number: return sqlite3_bind_double(query, i, number);
			case byte[] bytes when bytes.Length == 0: return sqlite3_bind_zeroblob(query, i, 0);
			case byte[] bytes: return sqlite3_bind_blob(query, i, bytes, bytes.Length, Copy);
			default:
				byte[] text = Text((string)value);
				return sqlite3_bind_text(query, i, text, text.Length - 1, Copy);
		}
	}

	static object Cell(IntPtr query, int i)
	{
		switch (sqlite3_column_type(query, i))
		{
			case 1: return sqlite3_column_int64(query, i);
			case 2: return sqlite3_column_double(query, i);
			case 3: return Read(sqlite3_column_text(query, i), sqlite3_column_bytes(query, i));
			case 4:
				IntPtr at = sqlite3_column_blob(query, i);
				var bytes = new byte[sqlite3_column_bytes(query, i)];
				if (bytes.Length > 0)
					Marshal.Copy(at, bytes, 0, bytes.Length);
				return bytes;
			default: return null;
		}
	}

	// A zero ends a text of C.
	static byte[] Text(string text) { return Encoding.UTF8.GetBytes(text + "\0"); }

	static string Read(IntPtr at, int length)
	{
		if (length < 0)
			for (length = 0; Marshal.ReadByte(at, length) != 0; )
				length++;
		var bytes = new byte[length];
		Marshal.Copy(at, bytes, 0, length);
		return Encoding.UTF8.GetString(bytes);
	}

	Exception Error() { return new InvalidOperationException(Read(sqlite3_errmsg(db), -1)); }

	public void Dispose() { sqlite3_close_v2(db); }

	delegate int Progress(IntPtr nothing);

#if ENABLE_IL2CPP
	[AOT.MonoPInvokeCallback(typeof(Progress))]
#endif
	static int Ends(IntPtr nothing) { return 1; }

	[DllImport(Library)] static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr system);
	[DllImport(Library)] static extern int sqlite3_close_v2(IntPtr db);
	[DllImport(Library)] static extern int sqlite3_changes(IntPtr db);
	[DllImport(Library)] static extern IntPtr sqlite3_errmsg(IntPtr db);
	[DllImport(Library)] static extern void sqlite3_progress_handler(IntPtr db, int steps, Progress handler, IntPtr nothing);
	[DllImport(Library)] static extern int sqlite3_limit(IntPtr db, int what, int most);
	[DllImport(Library)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int length, out IntPtr query, IntPtr rest);
	[DllImport(Library)] static extern int sqlite3_finalize(IntPtr query);
	[DllImport(Library)] static extern int sqlite3_step(IntPtr query);
	[DllImport(Library)] static extern int sqlite3_bind_parameter_count(IntPtr query);
	[DllImport(Library)] static extern int sqlite3_bind_null(IntPtr query, int i);
	[DllImport(Library)] static extern int sqlite3_bind_int64(IntPtr query, int i, long value);
	[DllImport(Library)] static extern int sqlite3_bind_double(IntPtr query, int i, double value);
	[DllImport(Library)] static extern int sqlite3_bind_text(IntPtr query, int i, byte[] text, int length, IntPtr copy);
	[DllImport(Library)] static extern int sqlite3_bind_blob(IntPtr query, int i, byte[] bytes, int length, IntPtr copy);
	[DllImport(Library)] static extern int sqlite3_bind_zeroblob(IntPtr query, int i, int length);
	[DllImport(Library)] static extern int sqlite3_column_count(IntPtr query);
	[DllImport(Library)] static extern IntPtr sqlite3_column_name(IntPtr query, int i);
	[DllImport(Library)] static extern int sqlite3_column_type(IntPtr query, int i);
	[DllImport(Library)] static extern long sqlite3_column_int64(IntPtr query, int i);
	[DllImport(Library)] static extern double sqlite3_column_double(IntPtr query, int i);
	[DllImport(Library)] static extern IntPtr sqlite3_column_text(IntPtr query, int i);
	[DllImport(Library)] static extern IntPtr sqlite3_column_blob(IntPtr query, int i);
	[DllImport(Library)] static extern int sqlite3_column_bytes(IntPtr query, int i);
}
```

`sqlite-net`, which many Unity games have, gives the same functions as `SQLite3.Prepare2`, `Step`, `ColumnType` and so on. Wrappers with a `Reader` do too: a row is what `Read()` gives, and `GetValue` its cells. Two things count. `Rows` closes its statement when `row` says false or throws. And an error of SQLite is an exception, never an empty list.

**One connection for both, or one for guests?** One is enough: the class says `query_only` only while a guest asks. A second one that you open for reading only (`SQLITE_OPEN_READONLY`) is safer still, and it does not see what your game has not committed yet.

## A game without SQLite

[samples/sqlite](../samples/sqlite) has SQLite as a plugin, 415 KB zipped, which a server can send. This class makes it an `ISqlite`:

```csharp OwnSqlite.cs
// OwnSqlite.cs: the same over samples/sqlite, for a game without a SQLite of its own.
using System;
using WasmCore.Samples;

sealed class OwnSqlite : ISqlite
{
	readonly Sqlite db;

	public OwnSqlite(Sqlite db) { this.db = db; }

	public int Execute(string sql, object[] values)
	{
		db.Run(sql, values);
		return db.Changes;
	}

	public void Rows(string sql, object[] values, Func<string[], object[], bool> row)
	{
		using (Statement query = db.Prepare(sql).Bind(values))
		{
			string[] names = null;
			while (query.Next())
			{
				if (names == null)
				{
					names = new string[query.Columns];
					for (int i = 0; i < names.Length; i++)
						names[i] = query.Name(i);
				}
				var cells = new object[names.Length];
				for (int i = 0; i < cells.Length; i++)
					cells[i] = query[i];
				if (!row(names, cells))
					return;
			}
		}
	}
}
```

```csharp
var sql = new Sql(new OwnSqlite(Sqlite.Open(new Module(File.ReadAllBytes("sqlite3.wasm")))));
```

A query without an end stops here at `Limits.Fuel`, without any brake of yours. But SQLite then stands in the middle of its work, and that database answers nothing more: open it again from what you saved last.

## How fast it is

10,000 heroes with a number, a name, a level, a number with a point and some bytes. JavaScript, IL2CPP on a PC (x64, `-O3`), the best of 30 rounds in milliseconds:

| The script asks for | SQLite 3.45.1 in C | ours as a plugin | the script alone, over its own list |
|---|---:|---:|---:|
| the ten best: `WHERE level > ? ORDER BY level DESC, id LIMIT 10` | 0.53 | 10.5 | 101 |
| the sum of all levels | 0.26 | 6.3 | 5.1 |
| one hero by its number | 0.02 | 0.14 | 2.5 |
| 100 rows of two columns | 0.27 | 0.59 | |
| 1,000 rows of two columns | 2.5 | 4.5 | |

- **Ask for few rows.** SQLite counts and sorts for nothing, and each row on its way to the script takes 2.5 µs.
- **With the tick *Fast JavaScript*** a row takes 1.2 µs, one hero 0.01 ms, and the script alone needs 38 ms for the ten best and 1.6 for the sum.
- **SQLite as a plugin is interpreted too.** It wins where it has an index or has to sort. A plain sum over a list that the script has anyway is as fast without it.
- SQLite 3.19.3 takes 1.1 ms for the ten best, and the same as the new one for the others.

`IL2CPP=1 test/Sql/run.sh time` measures it. `IL2CPP=1 test/Sql/run.sh` plays what this page says, on SQLite 3.19.3, the one of the computer, and ours. **No phone has run it yet.**
