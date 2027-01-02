# Let a script search in your database

Many games ship a SQLite. A class of your own gives it to scripts and plugins, some 40 lines to copy and change:

```csharp Database.cs
using System;
using System.Globalization;
using System.Text;
using PocketWasm;
using PocketWasm.Samples;

[Guest("db")]
public sealed partial class Database
{
	readonly Sqlite db;    // your wrapper; this one is of samples/sqlite, and yours has other names

	internal Database(Sqlite db) { this.db = db; }

	/// <summary>One SELECT or WITH without a ; in it, and a text for each ?. A list of objects as JSON.</summary>
	[GuestCanFail]
	public string Rows(string sql, string[] values)
	{
		string word = sql.TrimStart().Split(' ', '\n')[0].ToUpperInvariant();
		if (word != "SELECT" && word != "WITH" || sql.Contains(";") || sql.Contains("\0"))
			throw new ArgumentException("one SELECT or WITH, without a ;");
		var all = new StringBuilder("[");
		db.Run("PRAGMA query_only = 1");    // a DELETE can stand behind WITH: SQLite itself refuses it now
		try
		{
			using (Statement one = db.Prepare(sql))
				for (one.Bind(values); one.Next(); all.Append('}'))
				{
					all.Append(all.Length > 1 ? ",{" : "{");
					for (int i = 0; i < one.Columns; i++)
						all.Append(i > 0 ? "," : "").Append(Text(one.Name(i))).Append(':').Append(Json(one[i]));
					if (all.Length > 50000)
						throw new InvalidOperationException("too many rows: write LIMIT");
				}
		}
		finally { db.Run("PRAGMA query_only = 0"); }
		return all.Append(']').ToString();
	}

	static string Json(object x)
	{
		if (x is byte[])
			throw new InvalidOperationException("bytes: write hex(...)");
		// JavaScript has no whole numbers above 2^53, so they go as text.
		if (x == null || x is long n && Math.Abs((double)n) < 9007199254740992 || x is double d && Math.Abs(d) <= double.MaxValue)
			return x == null ? "null" : Convert.ToString(x, CultureInfo.InvariantCulture);
		return Text(Convert.ToString(x, CultureInfo.InvariantCulture));
	}

	static string Text(string x)
	{
		var r = new StringBuilder("\"");
		foreach (char c in x)
			r.Append(c < ' ' || c == '"' || c == '\\' ? "\\u" + ((int)c).ToString("x4") : c.ToString());
		return r.Append('"').ToString();
	}
}
```

```ts
const heroes: { id: string, level: string }[] = JSON.parse(db.rows("SELECT id, level FROM hero WHERE level > ? ORDER BY level DESC LIMIT 10", ["10"]))
```

- **SQLite does the work.** The ten best of 10,000 heroes take 0.7 ms with this class over SQLite 3.45.1 in C, and 102 ms when the script goes through a list of its own (IL2CPP, x64, the best of 30). In `samples/sqlite`, a plugin itself, the search takes 10 ms.
- **The script reads every table.** For plugins of others write `HeroesAbove(level)` instead: a method that answers one question. It is also the better way when you know the question today.
- **A query that never ends hangs the game.** `WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT count(*) FROM n` is enough, and no limit of a script counts in C. Your wrapper has to stop it: `sqlite3_progress_handler(db, 10000000, stop, null)`, where `stop` gives 1, ends each query after ten million steps of SQLite, or `sqlite3_interrupt` from another thread. Without either give `db` only to scripts that you tried yourself. The SQLite of `samples/sqlite` stops at its `Limits.Fuel`, and has to be opened again then.
- **Values are texts.** A column with a type makes a number of them, as `level` here. In a calculation write `CAST(? AS INTEGER)`.

`test/Sql/run.sh` plays this page. A larger form was built and measured, with values of all kinds, writing, limits and a tested wrapper for the C library: commit 086c58624, "merge the newest core into SQL for guests", 2026-12-28. It was taken out again, because it is 364 lines to keep for years, and up to 18 KB in the app.
