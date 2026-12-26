// The class of docs/atomics.md, as it stands there.
using System.Collections.Generic;
using WasmCore;

sealed class Threads
{
    readonly Store store = new Store();
    readonly Imports imports = new Imports();
    readonly Module module;
    readonly Queue<long> waiting = new Queue<long>();
    readonly Stack<Execution> begun = new Stack<Execution>();
    int count;

    public Threads(byte[] file, Wasi wasi)
    {
        module = new Module(file);
        imports.Add("env", "memory", store.MemoryFor(module));
        imports.Add("wasi", "thread-spawn", "i:i", c =>
        {
            waiting.Enqueue(c.Int(0));
            return ++count;
        });
        wasi.AddTo(imports, module);
        begun.Push(new Instance(module, imports, store).Begin("_start"));
    }

    // Once in each frame. True when the program is done.
    public bool Update(double milliseconds)
    {
        while (begun.Count > 0)
        {
            Execution last = begun.Peek();
            if (last.RunFor(milliseconds))
                begun.Pop();
            else if (last.IsWaiting && waiting.Count > 0)
            {
                int number = count - waiting.Count + 1;
                begun.Push(new Instance(module, imports, store).Begin("wasi_thread_start", number, waiting.Dequeue()));
            }
            else
                return false;
        }
        return true;
    }
}
