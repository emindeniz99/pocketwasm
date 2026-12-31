using System;
using System.Collections.Generic;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Samples
{
    /// <summary>What SQLite says is wrong. <see cref="Code"/> is its number: 19 for a row that a rule of the table forbids, 26 for bytes that are no database.</summary>
    sealed class SqliteException : Exception
    {
        public readonly int Code;

        public SqliteException(int code, string message)
            : base(message)
        {
            Code = code;
        }
    }

    /// <summary>
    /// A database of SQLite. In memory with the file that sqlite.org publishes (<see cref="Open"/>), and in a file of the device with a build of our own (<see cref="OpenFile"/>).
    /// One thread at a time. Close it with Dispose, and before it its statements.
    /// </summary>
    sealed class Sqlite : IDisposable
    {
        const int Row = 100,
            Done = 101;

        readonly Instance wasm;
        readonly Memory memory;
        readonly Dictionary<string, Function> functions = new Dictionary<string, Function>();
        readonly Services files;
        int db,
            room,
            roomBytes;
        bool isStopped;

        Sqlite(Instance instance, Memory of, Services services, string name)
        {
            wasm = instance;
            memory = of;
            files = services;
            int at = Put(name, out _),
                to = (int)Call("sqlite3_malloc", 4);
            // 6: read and write, and make it when it is not there.
            // SQLite would lock a file with a folder beside it, which stays when the system ends the app, and then the database is locked for ever. Nobody else is there: Services holds the folder. So no locks.
            int locks = services == null ? 0 : Put("unix-none", out _, true),
                code = (int)Call("sqlite3_open_v2", at, to, 6, locks);
            db = memory.ReadInt(to);
            Call("sqlite3_free", locks);
            Call("sqlite3_free", to);
            Good(code);
        }

        /// <summary>A database in memory: a new one, or the one whose bytes <see cref="Save"/> gave.</summary>
        /// <param name="sqlite">sqlite3.wasm of the npm package @sqlite.org/sqlite-wasm. One Module serves many databases.</param>
        public static Sqlite Open(Module sqlite, byte[] saved = null, Limits limits = null, double hoursEast = 0)
        {
            var store = new Store(limits);
            // It asks for more through emscripten_resize_heap.
            var memory = new Memory(store, 128, 32768);
            Imports imports = Emscripten.AddTo(
                new Imports { MissingFunctionsTrap = true }.Add("env", "memory", memory),
                hoursEast
            );
            var one = new Instance(sqlite, new Wasi().AddTo(imports, sqlite), store);
            one.Call("__wasm_call_ctors");
            var r = new Sqlite(one, memory, null, ":memory:");
            if (saved != null && saved.Length > 0)
                r.Load(saved);
            return r;
        }

        /// <summary>A database in a file of <c>services.Folder</c>, of which SQLite writes only the pages that changed. No second program may use the folder meanwhile.</summary>
        /// <param name="sqlite">What build.sh makes.</param>
        /// <param name="wasi">plugins/wasi.</param>
        public static Sqlite OpenFile(Module sqlite, Module wasi, Services services, string name, Limits limits = null)
        {
            Instance one = services.Start(sqlite, wasi, limits: limits);
            one.Call("_initialize");
            var r = new Sqlite(one, one.Memory, services, name);
            // Without it SQLite looks before each statement whether another program changed the file.
            r.Run("PRAGMA locking_mode = EXCLUSIVE");
            return r;
        }

        /// <summary>The number of the row that INSERT made last.</summary>
        public long LastId
        {
            get { return Call("sqlite3_last_insert_rowid", db); }
        }

        /// <summary>How many rows the last INSERT, UPDATE or DELETE changed.</summary>
        public int Changes
        {
            get { return (int)Call("sqlite3_changes", db); }
        }

        /// <summary>Runs one statement with values for its question marks, or many statements with ; between them and no values.</summary>
        public void Run(string sql, params object[] values)
        {
            int at = Put(sql, out int length, true),
                end = at + length;
            try
            {
                for (int from = at; from < end; )
                {
                    using (Statement one = Next(from, end - from, out from))
                        // The rest can be a comment or blanks.
                        if (one != null)
                            one.Run(values);
                }
            }
            finally
            {
                if (!isStopped)
                    Call("sqlite3_free", at);
            }
        }

        /// <summary>A statement to run often. It is read and planned only once.</summary>
        public Statement Prepare(string sql)
        {
            int at = Put(sql, out int length);
            return Next(at, length, out _) ?? throw new ArgumentException("there is no statement in it");
        }

        /// <summary>All rows, each with a value for each column: null, long, double, string or byte[].</summary>
        public List<object[]> Rows(string sql, params object[] values)
        {
            var rows = new List<object[]>();
            using (Statement one = Prepare(sql))
            {
                one.Bind(values);
                while (one.Next())
                {
                    var row = new object[one.Columns];
                    for (int i = 0; i < row.Length; i++)
                        row[i] = one[i];
                    rows.Add(row);
                }
            }
            return rows;
        }

        /// <summary>The first value of the first row, or null when there is no row.</summary>
        public object Value(string sql, params object[] values)
        {
            using (Statement one = Prepare(sql))
                return one.Bind(values).Next() ? one[0] : null;
        }

        /// <summary>Does all of it or nothing: when <paramref name="what"/> throws, the database is as before. Many changes are much faster this way.</summary>
        public void Together(Action what)
        {
            Run("BEGIN");
            try
            {
                what();
                Run("COMMIT");
            }
            catch
            {
                // Some errors end the transaction themselves.
                if (!isStopped && Call("sqlite3_get_autocommit", db) == 0)
                    Run("ROLLBACK");
                throw;
            }
        }

        /// <summary>The whole database as bytes, the same that a file of SQLite has. Write them with <c>Services.WriteFile</c>, which leaves the old file or the new one, whatever happens.</summary>
        public byte[] Save()
        {
            int main = Put("main", out _),
                size = (int)Call("sqlite3_malloc", 8),
                at = (int)Call("sqlite3_serialize", db, main, size, 0),
                length = memory.ReadInt(size);
            Call("sqlite3_free", size);
            if (at == 0 && length > 0)
                throw new SqliteException(7, "out of memory");
            byte[] bytes = memory.Read(at, at == 0 ? 0 : length).ToArray();
            Call("sqlite3_free", at);
            return bytes;
        }

        void Load(byte[] saved)
        {
            int at = (int)Call("sqlite3_malloc", saved.Length);
            if (at == 0)
                throw new SqliteException(7, "out of memory");
            memory.Write(at, saved);
            // 3: SQLite may make these bytes larger, and gives them back at the end, also after an error.
            Good((int)Call("sqlite3_deserialize", db, Put("main", out _), at, saved.Length, saved.Length, 3));
            // It looks at them only now.
            Value("SELECT count(*) FROM sqlite_schema");
        }

        /// <summary>Closes the database, and the files of <see cref="OpenFile"/>.</summary>
        public void Dispose()
        {
            if (db != 0 && !isStopped)
                Call("sqlite3_close_v2", db);
            db = 0;
            files?.Close();
        }

        // ---- how C# talks to it

        internal long Call(string name, params long[] arguments)
        {
            if (isStopped)
                throw new InvalidOperationException(
                    "a statement was stopped in the middle, so this database cannot go on. Open it again from what was saved last"
                );
            if (!functions.TryGetValue(name, out Function f))
                functions.Add(name, f = wasm.Function(name));
            try
            {
                return f.Call(arguments);
            }
            catch (WasmTrap)
            {
                isStopped = true;
                throw;
            }
        }

        internal void Good(int code)
        {
            if (code != 0)
                throw new SqliteException(code, Text((int)Call("sqlite3_errmsg", db)));
        }

        Statement Next(int sql, int length, out int rest)
        {
            int to = (int)Call("sqlite3_malloc", 8),
                code = (int)Call("sqlite3_prepare_v2", db, sql, length, to, to + 4),
                at = memory.ReadInt(to);
            rest = memory.ReadInt(to + 4);
            Call("sqlite3_free", to);
            Good(code);
            return at == 0 ? null : new Statement(this, at);
        }

        // Bytes in memory of SQLite. They stay until the next call of Put, or until sqlite3_free when keep is true.
        internal int Put(byte[] bytes, int length, bool keep = false)
        {
            int at = room;
            if (keep || length > roomBytes)
            {
                if (!keep)
                {
                    Call("sqlite3_free", room);
                    room = roomBytes = 0;
                }
                int size = Math.Max(length, 256);
                at = (int)Call("sqlite3_malloc", size);
                if (at == 0)
                    throw new SqliteException(7, "out of memory");
                if (!keep)
                {
                    room = at;
                    roomBytes = size;
                }
            }
            memory.Write(at, new ReadOnlySpan<byte>(bytes, 0, length));
            return at;
        }

        // Text with a 0 behind it. length: its bytes without the 0.
        internal int Put(string text, out int length, bool keep = false)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text + "\0");
            length = bytes.Length - 1;
            return Put(bytes, bytes.Length, keep);
        }

        internal string Text(int at)
        {
            return Emscripten.Text(memory, at);
        }

        internal Memory Memory
        {
            get { return memory; }
        }

        internal static bool IsRow(int code)
        {
            return code == Row;
        }

        internal static bool IsDone(int code)
        {
            return code == Done;
        }
    }

    /// <summary>A prepared statement: <c>Bind</c> its values, then <c>Next</c> until it gives false, or <c>Run</c> for one that has no rows. Then the same again.</summary>
    sealed class Statement : IDisposable
    {
        readonly Sqlite sqlite;
        int at,
            columns = -1;

        internal Statement(Sqlite of, int address)
        {
            sqlite = of;
            at = address;
        }

        /// <summary>Gives its question marks values: null, a whole number, float or double, bool, string or byte[].</summary>
        public Statement Bind(params object[] values)
        {
            Reset();
            int wants = (int)sqlite.Call("sqlite3_bind_parameter_count", at);
            if (values.Length != wants)
                throw new ArgumentException(
                    "the statement has " + wants + " places for values, and got " + values.Length
                );
            for (int i = 0; i < values.Length; i++)
                sqlite.Good((int)Bind(i + 1, values[i]));
            return this;
        }

        long Bind(int i, object value)
        {
            // -1: SQLite makes a copy.
            const long copy = -1;
            switch (value)
            {
                case null:
                    return sqlite.Call("sqlite3_bind_null", at, i);
                case string s:
                    int text = sqlite.Put(s, out int length);
                    return sqlite.Call("sqlite3_bind_text", at, i, text, length, copy);
                case byte[] b:
                    return b.Length == 0
                        ? sqlite.Call("sqlite3_bind_zeroblob", at, i, 0)
                        : sqlite.Call("sqlite3_bind_blob", at, i, sqlite.Put(b, b.Length), b.Length, copy);
                case double d:
                    return sqlite.Call("sqlite3_bind_double", at, i, Bits.Of(d));
                case float f:
                    return sqlite.Call("sqlite3_bind_double", at, i, Bits.Of((double)f));
                case bool yes:
                    return sqlite.Call("sqlite3_bind_int64", at, i, yes ? 1 : 0);
                case long l:
                    return sqlite.Call("sqlite3_bind_int64", at, i, l);
                case int n:
                    return sqlite.Call("sqlite3_bind_int64", at, i, n);
                default:
                    throw new ArgumentException(
                        "SQLite has no "
                            + value.GetType().Name
                            + ": give null, int, long, float, double, bool, string or byte[]"
                    );
            }
        }

        /// <summary>Goes to the next row. False: there is none.</summary>
        public bool Next()
        {
            int code = (int)sqlite.Call("sqlite3_step", at);
            if (Sqlite.IsRow(code))
                return true;
            if (!Sqlite.IsDone(code))
            {
                // The message is that of this statement until it is reset.
                try
                {
                    sqlite.Good(code);
                }
                finally
                {
                    Reset();
                }
            }
            Reset();
            return false;
        }

        /// <summary>Runs it to its end with these values.</summary>
        public void Run(params object[] values)
        {
            Bind(values);
            while (Next()) { }
        }

        void Reset()
        {
            // SQLite reads a statement again after another table was changed, and * can be more columns then.
            columns = -1;
            sqlite.Call("sqlite3_reset", at);
        }

        /// <summary>How many columns a row has.</summary>
        public int Columns
        {
            get { return columns >= 0 ? columns : columns = (int)sqlite.Call("sqlite3_column_count", at); }
        }

        public string Name(int column)
        {
            return sqlite.Text((int)sqlite.Call("sqlite3_column_name", at, Known(column)));
        }

        /// <summary>null, long, double, string or byte[].</summary>
        public object this[int column]
        {
            get
            {
                switch ((int)sqlite.Call("sqlite3_column_type", at, Known(column)))
                {
                    case 1:
                        return Long(column);
                    case 2:
                        return Double(column);
                    case 3:
                        return Text(column);
                    case 4:
                        return Bytes(column);
                    default:
                        return null;
                }
            }
        }

        public bool IsNull(int column)
        {
            return sqlite.Call("sqlite3_column_type", at, Known(column)) == 5;
        }

        public long Long(int column)
        {
            return sqlite.Call("sqlite3_column_int64", at, Known(column));
        }

        public int Int(int column)
        {
            long n = Long(column);
            // Not with checked: il2cpp looks only whether a number is too large, and makes 705032704 less of what is below.
            return n == (int)n ? (int)n : throw new OverflowException(n + " is no int");
        }

        public double Double(int column)
        {
            return Bits.Double(sqlite.Call("sqlite3_column_double", at, Known(column)));
        }

        /// <summary>The value as text, or null.</summary>
        public string Text(int column)
        {
            int text = (int)sqlite.Call("sqlite3_column_text", at, Known(column));
            return text == 0 ? null : sqlite.Memory.Text(text, (int)sqlite.Call("sqlite3_column_bytes", at, column));
        }

        /// <summary>The value as bytes, or null.</summary>
        public byte[] Bytes(int column)
        {
            if (IsNull(column))
                return null;
            int bytes = (int)sqlite.Call("sqlite3_column_blob", at, column),
                length = (int)sqlite.Call("sqlite3_column_bytes", at, column);
            return length == 0 ? new byte[0] : sqlite.Memory.Read(bytes, length).ToArray();
        }

        // SQLite gives null for a column that is not there, and nobody would see the mistake.
        int Known(int column)
        {
            return column >= 0 && column < Columns
                ? column
                : throw new ArgumentOutOfRangeException(nameof(column), "the statement has " + Columns + " columns");
        }

        public void Dispose()
        {
            if (at == 0)
                return;
            int one = at;
            at = 0;
            // After a statement that was stopped nothing of it can be given back, and the whole memory goes with the database.
            try
            {
                sqlite.Call("sqlite3_finalize", one);
            }
            catch (InvalidOperationException) { }
        }
    }
}
