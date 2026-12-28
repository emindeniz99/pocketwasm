#if WASM_GUESTS || !UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;

namespace WasmCore.Samples
{
    /// <summary>The SQLite of your game, whatever wraps it. docs/sql.md has one that calls the library by itself, and one over our own SQLite for a game without any.</summary>
    public interface ISqlite
    {
        /// <summary>Runs one statement and says how many rows it changed. An error of SQLite is an exception.</summary>
        /// <param name="values">For the question marks: null, long, double, string or byte[]. Give the same in rows.</param>
        int Execute(string sql, object[] values);

        /// <summary>Runs one statement and gives each row to <paramref name="row"/>: the names of the columns, and the values. It ends when <paramref name="row"/> says false, and closes the statement in each case.</summary>
        void Rows(string sql, object[] values, Func<string[], object[], bool> row);
    }

#if !WASM_NO_GUEST_PLUGINS
    /// <summary>Values of all kinds that SQLite has, for compiled plugins, which want types: a letter for each in Kinds, and the value in the list for that letter. n: null, w: Wholes, f: Numbers, t: Texts, b: Bytes.</summary>
    [Guest]
    public partial struct SqlValues
    {
        public string Kinds;
        public long[] Wholes;
        public double[] Numbers;
        public string[] Texts;
        public byte[][] Bytes;

        internal object[] List()
        {
            var list = new object[Kinds.Length];
            int w = 0,
                f = 0,
                t = 0,
                b = 0;
            for (int i = 0; i < list.Length; i++)
                switch (Kinds[i])
                {
                    case 'n':
                        break;
                    case 'w' when w < Wholes.Length:
                        list[i] = Wholes[w++];
                        break;
                    case 'f' when f < Numbers.Length:
                        list[i] = Numbers[f++];
                        break;
                    case 't' when t < Texts.Length:
                        list[i] = Texts[t++];
                        break;
                    case 'b' when b < Bytes.Length:
                        list[i] = Bytes[b++];
                        break;
                    default:
                        throw new ArgumentException("the kinds do not fit the values: " + Kinds);
                }
            return list;
        }

        internal static SqlValues Of(List<object> list)
        {
            var kinds = new char[list.Count];
            int w = 0,
                f = 0,
                t = 0,
                b = 0;
            for (int i = 0; i < kinds.Length; i++)
                if (list[i] == null || list[i] is DBNull)
                    kinds[i] = 'n';
                else if (list[i] is string && ++t > 0)
                    kinds[i] = 't';
                else if (list[i] is double && ++f > 0)
                    kinds[i] = 'f';
                else if (list[i] is long && ++w > 0)
                    kinds[i] = 'w';
                else if (list[i] is byte[] && ++b > 0)
                    kinds[i] = 'b';
                else
                    throw new ArgumentException("the game gives a value of SQLite as " + list[i].GetType().Name);
            var r = new SqlValues
            {
                Kinds = new string(kinds),
                Wholes = new long[w],
                Numbers = new double[f],
                Texts = new string[t],
                Bytes = new byte[b][],
            };
            for (int i = kinds.Length; --i >= 0; )
                switch (kinds[i])
                {
                    case 'w':
                        r.Wholes[--w] = (long)list[i];
                        break;
                    case 'f':
                        r.Numbers[--f] = (double)list[i];
                        break;
                    case 't':
                        r.Texts[--t] = (string)list[i];
                        break;
                    case 'b':
                        r.Bytes[--b] = (byte[])list[i];
                        break;
                }
            return r;
        }
    }

    [Guest]
    public partial struct SqlRows
    {
        /// <summary>Empty when there is no row.</summary>
        public string[] Columns;

        /// <summary>Row after row.</summary>
        public SqlValues Values;
    }
#endif

    /// <summary>
    /// The game's database for plugins and scripts, as "db". They read all of it, and write nothing until you raise <see cref="MostChanges"/>. Copy this file and change it; it needs no tick but the one for classes with [Guest]. docs/sql.md
    /// </summary>
    [Guest("db")]
    public sealed partial class Sql
    {
        readonly ISqlite game;

        /// <summary>More is an error, and never a shorter answer: a script that counts would count wrong.</summary>
        [GuestHidden]
        public int MostRows = 1000,
            MostBytes = 1 << 18;

        /// <summary>How many rows one statement may change. 0: guests only read. A statement that changes more is taken back, such as an UPDATE that forgot its WHERE. With 1 or more they can change every table that the game has, so think first of a method of your own such as pay(): it knows the rules of the game, and SQL does not.</summary>
        [GuestHidden]
        public int MostChanges;

        public Sql(ISqlite game)
        {
            this.game = game;
        }

        /// <summary>Such as 3019003 for 3.19.3. A script asks it before it uses what came later, such as window functions, 3025000.</summary>
        public int Version
        {
            get
            {
                string text = "0";
                game.Rows("SELECT sqlite_version()", new object[0], (names, row) => (text = (string)row[0]) == null);
                int number = 0,
                    part = 0,
                    parts = 0;
                foreach (char c in text + ".0.0.")
                    if (c != '.')
                        part = part * 10 + c - '0';
                    else if (parts++ < 3)
                    {
                        number = number * 1000 + part;
                        part = 0;
                    }
                return number;
            }
        }

        /// <summary>One statement that begins with SELECT, WITH or VALUES, and a value for each of its question marks. A script gets a list of objects, one for each row, with the names of the columns.</summary>
        public object[] Rows(string sql, params object[] values)
        {
            var rows = new List<object>();
            Read(sql, SqlText.Values(values), (names, row) =>
            {
                var one = new Dictionary<string, object>();
                for (int i = 0; i < row.Length; i++)
                    one[names[i]] = row[i];
                rows.Add(one);
            });
            return rows.ToArray();
        }

#if !WASM_NO_GUEST_PLUGINS
        /// <summary>For compiled plugins: one statement that begins with SELECT, WITH or VALUES, and a value for each of its question marks.</summary>
        [GuestCanFail]
        public SqlRows Table(string sql, SqlValues values)
        {
            string[] columns = new string[0];
            var all = new List<object>();
            Read(sql, values.List(), (names, row) =>
            {
                columns = names;
                all.AddRange(row);
            });
            return new SqlRows { Columns = columns, Values = SqlValues.Of(all) };
        }
#endif

        // SQLite itself refuses to write meanwhile, whatever stands in the statement.
        void Read(string sql, object[] values, Action<string[], object[]> give)
        {
            SqlText.Check(sql, " SELECT WITH VALUES ");
            string why = null;
            int rows = 0;
            long bytes = 0;
            game.Execute("PRAGMA query_only = 1", new object[0]);
            try
            {
                game.Rows(sql, values, (names, row) =>
                {
                    if (++rows > MostRows)
                        why = "more than " + MostRows + " rows: write LIMIT";
                    foreach (object one in row)
                        bytes +=
                            8
                            + (
                                one is string text ? text.Length * 2L
                                : one is byte[] blob ? blob.Length
                                : 0
                            );
                    if (bytes > MostBytes)
                        why = "the rows take more than " + MostBytes + " bytes: ask for fewer columns or rows";
                    if (why == null)
                        give(names, row);
                    return why == null;
                });
            }
            catch
            {
                SqlText.Try(game, "PRAGMA query_only = 0");
                throw;
            }
            game.Execute("PRAGMA query_only = 0", new object[0]);
            if (why != null)
                throw new InvalidOperationException(why);
        }

        /// <summary>One INSERT, UPDATE, DELETE or REPLACE, whole or not at all, and a value for each of its question marks. Tables, indexes and transactions belong to the game. Gives how many rows it changed.</summary>
        public int Execute(string sql, params object[] values)
        {
            return Write(sql, SqlText.Values(values));
        }

#if !WASM_NO_GUEST_PLUGINS
        /// <summary>For compiled plugins: one INSERT, UPDATE, DELETE or REPLACE, whole or not at all. Gives how many rows it changed.</summary>
        [GuestCanFail]
        public int Change(string sql, SqlValues values)
        {
            return Write(sql, values.List());
        }
#endif

        int Write(string sql, object[] given)
        {
            if (MostChanges == 0)
                throw new InvalidOperationException("this game lets guests only read its database");
            SqlText.Check(sql, " INSERT UPDATE DELETE REPLACE WITH ");
            object[] none = new object[0];
            // Works in a transaction of the game too, and leaves none open.
            game.Execute("SAVEPOINT guest", none);
            try
            {
                int changes = game.Execute(sql, given);
                if (changes > MostChanges)
                    throw new InvalidOperationException(
                        "it changes " + changes + " rows, and " + MostChanges + " are allowed. Is a WHERE missing?"
                    );
                game.Execute("RELEASE guest", none);
                return changes;
            }
            catch
            {
                SqlText.Try(game, "ROLLBACK TO guest");
                SqlText.Try(game, "RELEASE guest");
                throw;
            }
        }
    }

    static class SqlText
    {
        // Behind an error, which is the one to hear of.
        internal static void Try(ISqlite game, string sql)
        {
            try
            {
                game.Execute(sql, new object[0]);
            }
            catch (Exception) { }
        }

        /// <summary>What a script gives, as SQLite has it. JavaScript has one kind of number, so 10.0 is a whole one: else LIMIT ? would not take it.</summary>
        internal static object[] Values(object[] values)
        {
            for (int i = 0; i < values.Length; i++)
                if (values[i] is bool yes)
                    values[i] = yes ? 1L : 0L;
                else if (values[i] is double x && Math.Abs(x) <= 9007199254740991 && Math.Floor(x) == x)
                    values[i] = (long)x;
                else if (values[i] is double y && (double.IsNaN(y) || double.IsInfinity(y)))
                    throw new ArgumentException("SQL has no NaN and no Infinity");
                else if (
                    !(
                        values[i] == null
                        || values[i] is long
                        || values[i] is double
                        || values[i] is string
                        || values[i] is byte[]
                    )
                )
                    throw new ArgumentException(
                        "SQL takes null, numbers, texts, true, false and bytes, and no lists or objects"
                    );
            return values;
        }

        /// <summary>One statement, whose first word is one of these. Some wrappers run all statements of a text, and the second one could be anything.</summary>
        internal static void Check(string sql, string words)
        {
            // For SQLite the text would end here.
            if (sql.IndexOf('\0') >= 0)
                throw new ArgumentException("a zero in SQL");
            int from = After(sql, 0),
                to = from;
            while (to < sql.Length && (sql[to] | 32) >= 'a' && (sql[to] | 32) <= 'z')
                to++;
            if (
                to == from
                || words.IndexOf(" " + sql.Substring(from, to - from) + " ", StringComparison.OrdinalIgnoreCase) < 0
            )
                throw new ArgumentException("SQL begins with " + words.Trim().Replace(" ", ", ") + " here");
            for (int i = from; i < sql.Length; )
                if (sql[i] == ';')
                {
                    if (After(sql, i + 1) < sql.Length)
                        throw new ArgumentException("one statement at a time");
                    return;
                }
                else if ("'\"`[".IndexOf(sql[i]) >= 0)
                {
                    int end = sql.IndexOf(sql[i] == '[' ? ']' : sql[i], i + 1);
                    i = end < 0 ? sql.Length : end + 1;
                }
                else
                    i = Math.Max(i + 1, After(sql, i));
        }

        // Behind blanks and comments.
        static int After(string sql, int i)
        {
            while (i < sql.Length)
            {
                string end =
                    string.CompareOrdinal(sql, i, "--", 0, 2) == 0 ? "\n"
                    : string.CompareOrdinal(sql, i, "/*", 0, 2) == 0 ? "*/"
                    : null;
                if (end != null)
                {
                    int at = sql.IndexOf(end, i + 2, StringComparison.Ordinal);
                    i = at < 0 ? sql.Length : at + end.Length;
                }
                else if (" \t\r\n\f".IndexOf(sql[i]) >= 0)
                    i++;
                else
                    return i;
            }
            return i;
        }
    }
}
#endif
