// What a game keeps on the device: the state of an instance, and the files of Loader and SavedStart.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;
using Module = PocketWasm.Module;
using Type = PocketWasm.Type;

namespace Fuzz
{
    static class States
    {
        // A counter with a memory, a table, a global of each kind and segments that can be dropped.
        static readonly byte[] small = new Build()
            .Type("", "i")
            .Type("i", "i")
            .Add(4, 0x70, 1, 2, 9)
            .Add(5, 1, 1, 3)
            .Add(6, 0x7F, 1, 0x41, 0, 0x0B)
            .Add(6, 0x7E, 1, 0x42, 5, 0x0B)
            .Add(6, 0x7B, 1, 0xFD, 12, new byte[16], 0x0B)
            .Add(6, 0x70, 1, 0xD0, 0x70, 0x0B)
            .Add(6, 0x7F, 0, 0x41, 3, 0x0B)
            .Function(0, null, 0x23, 0, 0x41, 1, 0x6A, 0x24, 0, 0x41, 4, 0x23, 0, 0x36, 2, 0, 0x23, 0, 0x23, 4, 0x6A)
            .Function(
                1,
                null,
                0x20,
                0,
                0x40,
                0,
                0x1A,
                0xD2,
                0,
                0x20,
                0,
                0xFC,
                15,
                0,
                0x1A,
                0xFC,
                9,
                1,
                0xFC,
                13,
                0,
                0x3F,
                0
            )
            .Function(1, null, 0x20, 0, 0x11, 0, 0)
            .Export("count", 0, 0)
            .Export("grow", 0, 1)
            .Export("through", 0, 2)
            .Export("memory", 2, 0)
            .Add(9, 1, 0, 1, 0)
            .Add(12, 2)
            .Add(11, 0, 0x41, 8, 0x0B, 3, 1, 2, 3)
            .Add(11, 1, 2, 7, 7)
            .Bytes();
        static readonly Module module = new Module(small);

        static Instance Fresh()
        {
            return new Instance(module, null, new Store(Modules.Small()));
        }

        static byte[] first;

        // The start of a state says of which module it is. The input takes the place of all behind it, or is a change of a real one.
        public static void Restore(byte[] b)
        {
            first = first ?? Fresh().Save();
            if (b.Length == 0)
                return;
            byte[] state;
            if ((b[0] & 1) == 0)
                state = first.Take(20).Concat(b.Skip(1)).ToArray();
            else
            {
                state = (byte[])first.Clone();
                for (int i = 1; i + 2 < b.Length; i += 3)
                    state[20 + (b[i] | b[i + 1] << 8) % (state.Length - 20)] = b[i + 2];
            }
            Instance one = Fresh();
            byte[] copy = (byte[])state.Clone();
            try
            {
                one.Restore(state);
            }
            catch (WasmTrap e)
            {
                Modules.Good(e);
                Works(one);
                return;
            }
            if (!copy.SequenceEqual(state))
                throw new Found("it changed the bytes of the game");
            byte[] again = one.Save();
            Instance other = Fresh();
            other.Restore(again);
            if (!other.Save().SequenceEqual(again))
                throw new Found("a state that was taken is another one after it was saved");
            Works(one);
        }

        static void Works(Instance one)
        {
            foreach (
                (string name, long[] with) in new[]
                {
                    ("count", new long[0]),
                    ("through", new long[] { 0 }),
                    ("through", new long[] { 3 }),
                    ("grow", new long[] { 1 }),
                    ("count", new long[0]),
                }
            )
                try
                {
                    one.Call(name, with);
                }
                catch (WasmTrap e)
                {
                    Modules.Good(e);
                }
            // Another module of the store is what it was.
            if (new Instance(module, null, one.Store).Call("count") != 4)
                throw new Found("another instance of the store counts wrong");
        }

        static readonly string folder = Directory
            .CreateDirectory(
                Path.Combine(
                    Directory.Exists("/dev/shm") ? "/dev/shm" : Path.GetTempPath(),
                    "wasm-fuzz-" + Guid.NewGuid().ToString("N")
                )
            )
            .FullName;

        static byte[] Number(int n)
        {
            return new Build().Type("", "i").Function(0, null, 0x41, Build.S(n)).Export("f", 0, 0).Bytes();
        }

        // Files that Loader and SavedStart find damaged, or as somebody else wrote them with a right sum.
        public static void Kept(byte[] b)
        {
            if (b.Length < 2)
                return;
            foreach (string file in Directory.GetFiles(folder))
                File.Delete(file);
            byte[] rest = b.Skip(2).ToArray();
            string path = Path.Combine(folder, "one");
            KeptFile.Write(path, 3, 4, rest);
            if (!KeptFile.Read(path, out int version, out int mark).SequenceEqual(rest) || version != 3 || mark != 4)
                throw new Found("a kept file is not what was written");
            File.WriteAllBytes(path, b);
            if (KeptFile.Read(path, out _, out _) != null && b.Length < KeptFile.More)
                throw new Found("a file that is too short");
            File.Delete(path);

            bool loads = (b[0] & 1) == 0;
            Func<Instance> start = () =>
                new SavedStart(path, 5).Start(module, null, () => new Store(Modules.Small()), x => x.Call("count"));
            var loader = new Loader(folder, (n, v, f) => true);
            if (loads)
            {
                loader.Keep("m", 1, Number(1));
                loader.Keep("m", 2, Number(2));
            }
            else
            {
                start();
                start();
            }
            string[] files = Directory.GetFiles(folder);
            Array.Sort(files, StringComparer.Ordinal);
            string which = files[(b[0] >> 1) % files.Length];
            if ((b[1] & 1) == 0)
            {
                byte[] was = File.ReadAllBytes(which);
                for (int i = 0; i + 2 < rest.Length; i += 3)
                    was[(rest[i] | rest[i + 1] << 8) % was.Length] = rest[i + 2];
                if ((b[1] & 2) != 0)
                    Array.Resize(ref was, was.Length * (b[1] >> 2) / 64);
                File.WriteAllBytes(which, was);
            }
            else
            {
                KeptFile.Read(which, out version, out mark);
                KeptFile.Write(which, version + (b[1] >> 1 & 1), mark + (b[1] >> 2 & 3), rest);
            }
            if (!loads)
            {
                if (start().Call("count") < int.MinValue)
                    throw new Found("no number");
                return;
            }
            try
            {
                Module m = new Loader(folder, (n, v, f) => true).Find("m", 1);
                if (m == null)
                    return;
                m.ExportNames.ToString();
            }
            catch (WasmTrap e)
            {
                Modules.Good(e);
            }
        }
    }
}
