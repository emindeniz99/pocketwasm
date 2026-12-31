// race KIND FILE.wasm [BODIES [SLEEP]]: a pile of boxes that slides apart, 300 steps of 1/60 second with places read after each, and what a step takes. KIND: box3d, rapier, jolt. The last line is what race.mjs prints in Node.
using System;
using System.Diagnostics;
using System.IO;
using PocketWasm;

abstract class World
{
    public Instance wasm;
    public abstract void Box(bool moves, float x, float y, float z, float hx, float hy, float hz);
    public abstract void Step();
    public abstract void Place(int i, float[] seven);

    protected static long F(double x)
    {
        return Bits.Of((float)x);
    }

    protected float At(long address)
    {
        return Bits.Float(wasm.Memory.ReadInt((int)address));
    }
}

sealed class Box3D : World
{
    readonly Function step;
    long places;

    public Box3D(Module module, Limits limits, bool sleeps)
    {
        var imports = new Imports { MissingFunctionsTrap = true };
        imports.Add("env", "emscripten_notify_memory_growth", "i:", c => 0);
        new Wasi().AddTo(imports, module);
        wasm = new Instance(module, imports, new Store(limits));
        wasm.Call("_initialize");
        wasm.Call("start", 0, F(-9.81), 0, sleeps ? 1 : 0);
        step = wasm.Function("step");
    }

    public override void Box(bool moves, float x, float y, float z, float hx, float hy, float hz)
    {
        wasm.Call("box", moves ? 1 : 0, F(x), F(y), F(z), F(hx), F(hy), F(hz));
    }

    public override void Step()
    {
        places = step.Call(F(1 / 60.0), 4);
    }

    public override void Place(int i, float[] seven)
    {
        for (int k = 0; k < 7; k++)
            seven[k] = At(places + i * 32 + (k < 3 ? k : k + 1) * 4);
    }
}

sealed class Rapier : World
{
    readonly long[] parts;
    readonly long bodies,
        colliders,
        zero,
        straight;
    readonly bool sleeps;
    readonly Function step;
    readonly float[] four = new float[4];
    readonly System.Collections.Generic.List<long> all = new System.Collections.Generic.List<long>();

    public Rapier(Module module, Limits limits, bool sleeps)
    {
        this.sleeps = sleeps;
        var imports = new Imports { MissingFunctionsTrap = true };
        string[] names = module.ImportNames;
        for (int i = 1; i < names.Length; i += 2)
        {
            string name = names[i];
            if (name.StartsWith("__wbg_set_index_", StringComparison.Ordinal))
                imports.Add(names[i - 1], name, "iif:", c =>
                {
                    four[c.Int(1)] = Bits.Float(c.Long(2));
                    return 0;
                });
            else if (name.StartsWith("__wbg_now_", StringComparison.Ordinal))
                imports.Add(names[i - 1], name, "i:d", c => 0);
            else if (name.StartsWith("__wbg_static_accessor_", StringComparison.Ordinal) || name.StartsWith("__wbg_performance_", StringComparison.Ordinal) || name == "__wbindgen_object_clone_ref")
                imports.Add(names[i - 1], name, null, c => 1);
            else if (name == "__wbindgen_object_drop_ref" || name.StartsWith("__wbg___wbindgen_is_undefined_", StringComparison.Ordinal))
                imports.Add(names[i - 1], name, null, c => 0);
        }
        wasm = new Instance(module, imports, new Store(limits));
        zero = wasm.Call("rawvector_new", 0, 0, 0);
        straight = wasm.Call("rawrotation_identity");
        parts = new[]
        {
            wasm.Call("rawphysicspipeline_new"),
            wasm.Call("rawvector_new", 0, F(-9.81), 0),
            wasm.Call("rawintegrationparameters_new"),
            wasm.Call("rawislandmanager_new"),
            wasm.Call("rawbroadphase_new"),
            wasm.Call("rawnarrowphase_new"),
            bodies = wasm.Call("rawrigidbodyset_new"),
            colliders = wasm.Call("rawcolliderset_new"),
            wasm.Call("rawsoftbodyset_new"),
            wasm.Call("rawimpulsejointset_new"),
            wasm.Call("rawmultibodyjointset_new"),
            wasm.Call("rawccdsolver_new"),
        };
        step = wasm.Function("rawphysicspipeline_step");
    }

    public override void Box(bool moves, float x, float y, float z, float hx, float hy, float hz)
    {
        long one = F(1),
            at = wasm.Call("rawvector_new", F(x), F(y), F(z));
        // Mass, damping and the rest are 0; it may move and turn on each axis.
        long body = wasm.Call("rawrigidbodyset_createRigidBody", bodies, 1, at, straight, one, 0, 0, zero, zero, zero, zero, straight, 1, 1, 1, 1, 1, 1, 0, 0, moves ? 0 : 1, sleeps ? 1 : 0, 0, 0, 0, 0, 0, 0);
        long shape = wasm.Call("rawshape_cuboid", F(hx), F(hy), F(hz)),
            to = wasm.Call("__wbindgen_add_to_stack_pointer", -16);
        wasm.Call("rawcolliderset_createCollider", to, colliders, 1, shape, zero, straight, 0, 0, zero, zero, straight, one, F(0.5), 0, 0, 0, 0, 0xFFFFFFFF, 0xFFFFFFFF, 15, 0, 0, 0, 0, 1, body, bodies);
        wasm.Call("__wbindgen_add_to_stack_pointer", 16);
        all.Add(body);
    }

    public override void Step()
    {
        step.Call(parts);
    }

    public override void Place(int i, float[] seven)
    {
        wasm.Call("rawrigidbodyset_rbTranslation", bodies, all[i], 1);
        Array.Copy(four, seven, 3);
        wasm.Call("rawrigidbodyset_rbRotation", bodies, all[i], 1);
        Array.Copy(four, 0, seven, 3, 4);
    }
}

// jolt-physics 1.1.2: names.py THE.js prints which short name is which.
sealed class Jolt : World
{
    readonly long jolt,
        bodies;
    readonly bool sleeps;
    readonly Function step;
    readonly System.Collections.Generic.List<long> all = new System.Collections.Generic.List<long>();

    public Jolt(Module module, Limits limits, bool sleeps)
    {
        this.sleeps = sleeps;
        var imports = new Imports { MissingFunctionsTrap = true };
        // More memory, as emscripten_resize_heap.
        imports.Add("a", "h", "i:i", c => c.Memory.Grow(((uint)c.Int(0) + 65535L) / 65536 - c.Memory.Pages) < 0 ? 0 : 1);
        // The clock; and no variables of an environment.
        imports.Add("a", "b", ":d", c => 0);
        imports.Add("a", "k", "ii:i", c => 0);
        imports.Add("a", "l", "ii:i", c =>
        {
            c.Memory.WriteInt(c.Int(0), 0);
            c.Memory.WriteInt(c.Int(1), 0);
            return 0;
        });
        wasm = new Instance(module, imports, new Store(limits));
        wasm.Call("p");
        // Layer 0 stands still and layer 1 moves; 0 meets 1, and 1 meets itself.
        long settings = wasm.Call("CBa"),
            pairs = wasm.Call("hBa", 2),
            table = wasm.Call("bBa", 2, 2);
        wasm.Call("kBa", pairs, 0, 1);
        wasm.Call("kBa", pairs, 1, 1);
        wasm.Call("cBa", table, 0, wasm.Call("WAa", 0));
        wasm.Call("cBa", table, 1, wasm.Call("WAa", 1));
        wasm.Call("QBa", settings, pairs);
        wasm.Call("MBa", settings, table);
        wasm.Call("OBa", settings, wasm.Call("fBa", table, 2, pairs, 2));
        jolt = wasm.Call("UBa", settings);
        bodies = wasm.Call("Aca", wasm.Call("WBa", jolt));
        step = wasm.Function("VBa");
    }

    public override void Box(bool moves, float x, float y, float z, float hx, float hy, float hz)
    {
        long shape = wasm.Call("Ny", wasm.Call("nn", F(hx), F(hy), F(hz)), F(0.05)),
            make = wasm.Call("kh", shape, /* 64 bits */ wasm.Call("yo", Bits.Of((double)x), Bits.Of((double)y), Bits.Of((double)z)), wasm.Call("Aq", 0, 0, 0, F(1)), moves ? 2 : 0, moves ? 1 : 0);
        wasm.Call("Zh", make, sleeps ? 1 : 0);
        wasm.Call("$h", make, F(0.5));
        long body = wasm.Call("b0", bodies, make);
        wasm.Call("o0", bodies, wasm.Call("O_", body), moves ? 0 : 1);
        all.Add(body);
    }

    public override void Step()
    {
        step.Call(jolt, F(1 / 60.0), 1);
    }

    public override void Place(int i, float[] seven)
    {
        long at = wasm.Call("L$", all[i]);
        for (int k = 0; k < 3; k++)
            seven[k] = At(at + k * 4);
        at = wasm.Call("M$", all[i]);
        for (int k = 0; k < 4; k++)
            seven[3 + k] = At(at + k * 4);
    }
}

static class Race
{
    static int Main(string[] a)
    {
        int count = a.Length > 2 ? int.Parse(a[2]) : 50;
        bool sleeps = a.Length > 3;
        byte[] file = File.ReadAllBytes(a[1]);
        var watch = Stopwatch.StartNew();
        var module = new Module(file);
        // With run.sh: a module as C# of to-csharp.
        Engine.Attach(module);
        double read = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        var limits = new Limits { Bytes = 256 << 20 };
        World world =
            a[0] == "box3d" ? new Box3D(module, limits, sleeps)
            : a[0] == "rapier" ? (World)new Rapier(module, limits, sleeps)
            : new Jolt(module, limits, sleeps);
        // Layers of ten, each a third of a box further, so that the upper ones fall down. All numbers here are exact as a float.
        world.Box(false, 0, -0.5f, 0, 50, 0.5f, 50);
        for (int i = 0; i < count; i++)
            world.Box(true, i % 5 * 1.125f + i / 10 * 0.3125f, 0.625f + i / 10 * 1.0625f, i / 5 % 2 * 1.125f, 0.5f, 0.5f, 0.5f);
        double start = watch.Elapsed.TotalMilliseconds;
        var seven = new float[7];
        var times = new double[300];
        uint hash = 2166136261;
        for (int n = 0; n < times.Length; n++)
        {
            watch.Restart();
            world.Step();
            for (int i = 0; i <= count; i++)
                world.Place(i, seven);
            times[n] = watch.Elapsed.TotalMilliseconds;
        }
        double highest = 0;
        for (int i = 1; i <= count; i++)
        {
            world.Place(i, seven);
            highest = Math.Max(highest, seven[1]);
            foreach (float f in seven)
                hash = (hash ^ (uint)Bits.Of(f)) * 16777619;
        }
        double Mean(int from, int to)
        {
            double sum = 0;
            for (int i = from; i < to; i++)
                sum += times[i];
            return sum / (to - from);
        }
        double falling = Mean(10, 100),
            lying = Mean(200, 300);
        Array.Sort(times);
        Console.WriteLine("read " + read.ToString("0") + " ms, start " + start.ToString("0") + " ms; a step while they fall " + falling.ToString("0.00") + " ms, when they lie " + lying.ToString("0.00") + ", the slowest but 5 of 300: " + times[294].ToString("0.00"));
        Console.WriteLine(a[0] + " " + count + (sleeps ? " sleep " : " ") + hash.ToString("x8") + " highest " + highest.ToString("0.000"));
#if WASM_PROFILE
        File.WriteAllText(a[1] + ".profile", world.wasm.Profile());
#endif
        return 0;
    }
}
