using System;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Samples
{
    /// <summary>
    /// What a module that Emscripten built asks its JavaScript for, as far as a game has it: more memory, the time, and "there is no such file".
    /// For modules whose imports have their names. In many packages from npm they have one letter each, and then only their JavaScript says what it is.
    /// </summary>
    static class Emscripten
    {
        // Numbers of WASI, which Emscripten uses too.
        const int NoSuchFile = 44,
            NotThere = 52;

        /// <param name="hoursEast">What the module takes for the local time: so many hours before the time of Greenwich.</param>
        public static Imports AddTo(Imports imports, double hoursEast = 0)
        {
            Func<double> now = () => (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
            imports
                .Add("env", "emscripten_resize_heap", "i:i", c => Grow(c.Memory, (uint)c.Int(0)) ? 1 : 0)
                .Add("env", "emscripten_get_heap_max", ":i", c => 2147418112)
                .Add("env", "emscripten_date_now", ":d", c => Bits.Of(now()))
                .Add("env", "emscripten_get_now", ":d", c => Bits.Of(now()))
                .Add("env", "_tzset_js", null, c => 0)
                .Add("env", "_localtime_js", null, c => Local(c, hoursEast))
                .Add("env", "_setitimer_js", null, c => 0)
                .Add("env", "_emscripten_runtime_keepalive_clear", null, c => 0)
                .Add("env", "_abort_js", null, c => throw new WasmTrap(TrapKind.Trap, "the module gave up (abort)"))
                .Add("env", "emscripten_memcpy_big", null, Copy)
                .Add("env", "__syscall_getcwd", "ii:i", c =>
                {
                    c.Memory.Write(c.Int(0), new byte[] { (byte)'/', 0 });
                    return 2;
                });
            // Files: there are none.
            foreach (string one in "openat faccessat fstat64 lstat64 newfstatat stat64 readlinkat unlinkat".Split(' '))
                imports.Add("env", "__syscall_" + one, null, c => -NoSuchFile);
            foreach (string one in "chmod fchmod fchown32 fcntl64 ftruncate64 ioctl mkdirat rmdir utimensat".Split(' '))
                imports.Add("env", "__syscall_" + one, null, c => -NotThere);
            imports
                .Add("env", "__syscall_geteuid32", null, c => 0)
                .Add("env", "_mmap_js", null, c => -NotThere)
                .Add("env", "_munmap_js", null, c => -NotThere);
            // They tell JavaScript about classes and types of C++. A module that also exports its functions in C works without.
            foreach (
                string one in "constant void bool integer float std_string std_wstring emval memory_view bigint".Split(
                    ' '
                )
            )
                imports.Add("env", "_embind_register_" + one, null, c => 0);
            return imports;
        }

        // To so many bytes, and some more if there is room, so that it does not ask for each page.
        public static bool Grow(Memory memory, long bytes)
        {
            long pages = (bytes - memory.Size + 65535) >> 16;
            return pages <= 0 || memory.Grow(pages + memory.Pages / 5) >= 0 || memory.Grow(pages) >= 0;
        }

        public static long Copy(Call c)
        {
            int length = c.Int(2);
            c.Spend((uint)length >> 2);
            c.Memory.Write(c.Int(0), c.Memory.Read(c.Int(1), length).ToArray());
            return 0;
        }

        /// <summary>A text of C, which has a 0 at its end.</summary>
        public static string Text(Memory memory, int at)
        {
            int length = 0;
            while (memory.Read(at + length, 1)[0] != 0)
                length++;
            return memory.Text(at, length);
        }

        // struct tm: seconds, minutes, hours, day, month from 0, years since 1900, day of the week, day of the year from 0, summer time, seconds east of Greenwich.
        static long Local(Call c, double hoursEast)
        {
            // The years 1 to 9999, which DateTime has.
            double seconds = Math.Max(-62135510400, Math.Min(c.Long(0), 253402214400)) + hoursEast * 3600;
            DateTime t = new DateTime(1970, 1, 1).AddSeconds(seconds);
            int at = c.Int(1);
            int[] all =
            {
                t.Second,
                t.Minute,
                t.Hour,
                t.Day,
                t.Month - 1,
                t.Year - 1900,
                (int)t.DayOfWeek,
                t.DayOfYear - 1,
                0,
                (int)(hoursEast * 3600),
            };
            for (int i = 0; i < all.Length; i++)
                c.Memory.WriteInt(at + i * 4, all[i]);
            return 0;
        }
    }
}
