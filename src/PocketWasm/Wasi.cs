#if !WASM_NO_WASI
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace PocketWasm
{
    /// <summary>The part of WASI preview 1 that programs of C, Rust and others need to start and to print: arguments, variables of the environment, the clock, random bytes, the standard streams, the end.
    /// No files and no network: a call for them says that it is not supported.</summary>
    public sealed class Wasi
    {
        /// <summary>The arguments of the program, the first one is its name.</summary>
        public string[] Arguments = { "main" };

        /// <summary>Variables of the environment, as "NAME=value".</summary>
        public string[] Environment = new string[0];

        /// <summary>Gets what the program writes: 1 for standard output, 2 for errors, and the bytes. Without it nobody sees them; outside of Unity one line on the standard error says so, at the first.</summary>
        public Action<int, byte[]> Write;

#if !UNITY_5_3_OR_NEWER
        bool isTold;
#endif

        /// <summary>Gives what the program reads: at most so many bytes, none at the end.</summary>
        public Func<int, byte[]> Read;

        /// <summary>Fills an array with random bytes. Without it they come from new GUIDs, whose bytes the system chooses.</summary>
        public Action<byte[]> Random;

        /// <summary>The time in nanoseconds since 1970. Without it, the clock of the system.</summary>
        public Func<long> Now;

        const string Name = "wasi_snapshot_preview1";
        const int Success = 0,
            BadFile = 8,
            Invalid = 28,
            NotSupported = 58,
            NoPlaces = 70;

#if WASM_ATOMICS || !WASM_NO_LOWERED && !WASM_NO_PIECES
        // It belongs to another module than the others: "wasi".
        const string Spawn = "thread-spawn";
#endif

        // With their types: a module that says another one is not linked. Answer has the numbers of the places here.
        static readonly string[] Names = (
            "args_sizes_get ii:i args_get ii:i environ_sizes_get ii:i environ_get ii:i clock_res_get ii:i clock_time_get ili:i random_get ii:i proc_exit i: sched_yield :i "
            + "fd_write iiii:i fd_read iiii:i fd_fdstat_get ii:i fd_close i:i fd_prestat_get ii:i fd_prestat_dir_name iii:i "
            + "fd_seek ilii:i fd_tell ii:i fd_pread iiili:i fd_pwrite iiili:i"
#if WASM_ATOMICS || !WASM_NO_LOWERED && !WASM_NO_PIECES
            + " "
            + Spawn
            + " i:i"
#endif
        ).Split(' ');

        /// <summary>Gives a module what it imports of WASI. A function of WASI that you gave before stays.</summary>
        public Imports AddTo(Imports imports, Module module)
        {
            string[] names = module.ImportNames;
            for (int i = 0; i < names.Length; i += 2)
            {
                string name = Name;
#if WASM_ATOMICS || !WASM_NO_LOWERED && !WASM_NO_PIECES
                if (names[i + 1] == Spawn)
                    name = "wasi";
#endif
                if (names[i] != name || imports.Has(name, names[i + 1]))
                    continue;
                int which = Names.Length - 2;
                while (which >= 0 && Names[which] != names[i + 1])
                    which -= 2;
                imports.Add(name, names[i + 1], which < 0 ? null : Names[which + 1], c => Answer(which / 2, c));
            }
            return imports;
        }

        /// <summary>Runs a program: its function _start. Gives the number that it ends with.</summary>
        public static int Run(Instance instance)
        {
            return instance.Run();
        }

        long Answer(int which, Call c)
        {
            switch (which)
            {
                case 0:
                    return Sizes(c, Arguments);
                case 1:
                    return List(c, Arguments);
                case 2:
                    return Sizes(c, Environment);
                case 3:
                    return List(c, Environment);
                case 4:
                    Put(c, c.Int(1), 1000, 8);
                    return Success;
                case 5:
                    Put(c, c.Int(2), Time(c.Int(0)), 8);
                    return c.Int(0) > 3 ? Invalid : Success;
                case 6:
                {
                    c.Spend(c.Int(1));
                    c.Memory.Check(c.Int(0), c.Int(1));
                    c.Memory.Store.Fits((uint)c.Int(1));
                    c.Memory.Write(c.Int(0), Bytes(c.Int(1)));
                    return Success;
                }
                case 7:
                    throw new WasmTrap(TrapKind.Exit, "the program ended itself", null, c.Int(0));
                case 8:
                    return Success;
                case 9:
                    return Stream(c, true);
                case 10:
                    return Stream(c, false);
                case 11:
                    // A stream that is no file: reading and writing are allowed, moving in it is not.
                    if ((uint)c.Int(0) > 2)
                        return BadFile;
                    Put(c, c.Int(1), 2, 8);
                    Put(c, c.Int(1) + 8, 0x42, 8);
                    Put(c, c.Int(1) + 16, 0, 8);
                    return Success;
                case 12:
                case 13:
                case 14:
                    return BadFile;
                case 15:
                case 16:
                case 17:
                case 18:
                    return (uint)c.Int(0) > 2 ? BadFile : NoPlaces;
#if WASM_ATOMICS || !WASM_NO_LOWERED && !WASM_NO_PIECES
                case 19:
                    // No thread starts here. pthread_create gives EAGAIN then, and a thread of Rust an error.
                    return -1;
#endif
                default:
                    return NotSupported;
            }
        }

        static void Put(Call c, int at, long value, int size)
        {
            c.Memory.Write(at, BitConverter.GetBytes(value).AsSpan(0, size));
        }

        static int Get(Call c, int at)
        {
            return c.Memory.ReadInt(at);
        }

        long Time(int clock)
        {
            if (clock == 0)
                return Now != null ? Now() : (DateTime.UtcNow.Ticks - 621355968000000000) * 100;
            return (long)(Stopwatch.GetTimestamp() * (1000000000.0 / Stopwatch.Frequency));
        }

        byte[] Bytes(int count)
        {
            var r = new byte[count];
            if (Random != null)
            {
                Random(r);
                return r;
            }
            // Of the 16 bytes of a GUID, 7 and 8 have fixed bits, so take the first six.
            for (int i = 0; i < count; i += 6)
                Array.Copy(Guid.NewGuid().ToByteArray(), 0, r, i, Ints.Min(6, count - i));
            return r;
        }

        static long Sizes(Call c, string[] texts)
        {
            int size = 0;
            foreach (string one in texts)
                size += Encoding.UTF8.GetByteCount(one) + 1;
            Put(c, c.Int(0), texts.Length, 4);
            Put(c, c.Int(1), size, 4);
            return Success;
        }

        static long List(Call c, string[] texts)
        {
            int at = c.Int(1);
            for (int i = 0; i < texts.Length; i++)
            {
                byte[] b = Encoding.UTF8.GetBytes(texts[i] + "\0");
                Put(c, c.Int(0) + i * 4, at, 4);
                c.Memory.Write(at, b);
                at += b.Length;
            }
            return Success;
        }

        // The buffers are a list of places and lengths.
        long Stream(Call c, bool write)
        {
            int stream = c.Int(0),
                list = c.Int(1),
                count = c.Int(2),
                all = 0;
            if (write ? stream != 1 && stream != 2 : stream != 0)
                return BadFile;
            // A count of more than 2^31 ends at the end of the memory.
            for (int i = 0; i != count; i++)
            {
                int at = Get(c, list + i * 8),
                    size = Get(c, list + i * 8 + 4);
                ReadOnlySpan<byte> part = c.Memory.Read(at, size);
                c.Spend(size + 16);
                if (write)
                {
                    if (size > 0)
                    {
                        Write?.Invoke(stream, part.ToArray());
#if !UNITY_5_3_OR_NEWER
                        if (Write == null)
                            Fail.Unheard(ref isTold);
#endif
                    }
                    all += size;
                    continue;
                }
                byte[] got = Read?.Invoke(size) ?? new byte[0];
                if (got.Length > size)
                    Array.Resize(ref got, size);
                c.Memory.Write(at, got);
                all += got.Length;
                if (got.Length < size)
                    break;
            }
            Put(c, c.Int(3), all, 4);
            return Success;
        }
    }
}
#endif
