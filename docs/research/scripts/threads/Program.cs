// threads FILE...: does the core take programs for threads? Reads each, gives it the memory that it asks for and answers 0 to every function, lets it start, and calls its constructors and malloc. A sum over all memory after each step. v8.js does the same.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using PocketWasm;

static class Program
{
    static int Main(string[] files)
    {
        int code = 0;
        foreach (string file in files)
        {
            string line = Path.GetFileName(file);
            Module m;
            try { m = new Module(File.ReadAllBytes(file)); }
            catch (WasmTrap e) { Console.WriteLine(line + "\tREFUSED " + e.Message); continue; }
            var asked = new List<string>();
            var store = new Store(new Limits { Bytes = 4L << 30, Fuel = 2_000_000_000 });
            var imports = new Imports();
            Memory memory = store.MemoryFor(m);
            foreach (Item one in m.Imports)
            {
                string name = one.Module + "." + one.Name;
                if (one.Kind == ExternKind.Function)
                    imports.Add(one.Module, one.Name, null, c => { if (!asked.Contains(name)) asked.Add(name); return one.Name == "__pthread_create_js" ? 6 : one.Name == "emscripten_num_logical_cores" ? 4 : 0; });
                else if (one.Kind == ExternKind.Memory)
                    imports.Add(one.Module, one.Name, memory);
                else if (one.Kind == ExternKind.Global)
                    imports.Add(one.Module, one.Name, new Global(store, one.Type == 0x7E ? 'l' : 'i', one.Type == 0x7E ? 0 : one.Name == "__memory_base" ? 1024 : one.Name.Contains("stack") ? 1 << 20 : 0, one.Mutable));
#if !WASM_NO_EXCEPTIONS
                else if (one.Kind == ExternKind.Tag)
                    imports.Add(one.Module, one.Name, new Tag(store, store.Intern(one.Function)));
#endif
                else if (one.Kind == ExternKind.Table)
                    imports.Add(one.Module, one.Name, new Table(store, 'r', (int)one.Min));
            }
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            Lowered.AddTo(imports);
#endif
            try
            {
                var i = new Instance(m, imports, store);
                memory ??= i.Memory;
                line += "\tstarts " + Hash(memory);
                string first = m.Exports.Where(e => e.Kind == ExternKind.Function && i.Function(e.Name).Signature == ":").Select(e => e.Name).FirstOrDefault();
                line += "\t" + Try(i, new[] { "_initialize", "__wasm_call_ctors", "__wbindgen_start", first }.FirstOrDefault(n => n != null && i.Export(n) != null)) + "\t" + Hash(memory);
                line += "\t" + Try(i, new[] { "malloc", "_malloc", "__wbindgen_malloc", "__wbindgen_export_0" }.FirstOrDefault(n => i.Export(n) != null), 1000, 8, 0) + "\t" + Hash(memory);
                if (i.Export("_FusedMatMul") != null)
                    line += "\t" + Tensors(i, memory);
                line += "\tasked " + string.Join(" ", asked);
            }
            catch (WasmTrap e) { line += "\tREFUSED " + e.Kind + " " + e.Message; code = 1; }
            Console.WriteLine(line);
        }
        return code;
    }

    // TensorFlow: the product of two matrices of 64 x 64, and a sum, with one thread and with four that cannot start.
    static string Tensors(Instance i, Memory m)
    {
        string said = "";
        foreach (int threads in Environment.GetEnvironmentVariable("FOUR") != null ? new[] { 1, 4 } : new[] { 1 })
            try
            {
                i.Call("init_with_threads_count", threads);
                int a = (int)i.Call("malloc", 16384), b = (int)i.Call("malloc", 16384), c = (int)i.Call("malloc", 16384), shape = (int)i.Call("malloc", 12), id = threads * 10;
                for (int k = 0; k < 4096; k++)
                {
                    m.WriteInt(a + k * 4, (int)Bits.Of(k % 17 / 3f - 1));
                    m.WriteInt(b + k * 4, (int)Bits.Of(k % 23 / 7f - 1));
                }
                m.WriteInt(shape, 1); m.WriteInt(shape + 4, 64); m.WriteInt(shape + 8, 64);
                i.Call("register_tensor", id, 4096, a); i.Call("register_tensor", id + 1, 4096, b); i.Call("register_tensor", id + 2, 4096, c);
                i.Call("_FusedMatMul", id, shape, 3, id + 1, shape, 3, 0, 0, 0, 0, 0, 0, id + 2);
                said += threads + " threads: " + Sum(m, c);
                i.Call("Add", id, shape, 3, id + 1, shape, 3, 1, id + 2);
                said += " " + Sum(m, c) + " of " + i.Call("get_threads_count") + "; ";
            }
            catch (WasmTrap e) { Console.Error.WriteLine(e.Message); said += threads + " threads: trap; "; }
        return said;
    }

    static int Sum(Memory m, int at)
    {
        int h = 17;
        for (int k = 0; k < 4096; k++)
            h = (h ^ m.ReadInt(at + k * 4)) * 0x01000193 + (int)((uint)h >> 15);
        return h;
    }

    static int Hash(Memory m)
    {
        int h = 17;
        for (int k = 0; k < m.Words.Length; k++)
        {
            int[] page = m.Words[k];
            if (page == null || page.All(x => x == 0))
                continue;
            h = (h ^ k * 16384) * 0x01000193 + (int)((uint)h >> 15);
            foreach (int x in page)
                h = (h ^ x) * 0x01000193 + (int)((uint)h >> 15);
        }
        return h;
    }

    static string Try(Instance i, string name, params long[] a)
    {
        if (name == null)
            return "-";
        try
        {
            Function f = i.Function(name);
            int count = f.Signature.IndexOf(':');
            long r = f.Call(a.Concat(new long[count]).Take(count).ToArray());
            return name + (f.Signature.EndsWith(":") ? "" : " = " + (f.Signature.EndsWith("l") ? r : (int)r)) + " ok";
        }
        catch (WasmTrap e) { Console.Error.WriteLine(name + ": " + e.Message); return name + " trap"; }
    }
}
