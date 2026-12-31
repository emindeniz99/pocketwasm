using System;
using System.Collections.Generic;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Languages
{
    /// <summary>
    /// What programs of Emscripten want beside WASI, the module "env": the clock, a memory that grows, and the ways in which setjmp and C++ exceptions leave a function when they are made without WebAssembly's exceptions.
    /// Compile with -sSTANDALONE_WASM. With -fwasm-exceptions -sWASM_LEGACY_EXCEPTIONS=0, for C -sSUPPORT_LONGJMP=wasm, a program needs almost nothing of this, is faster, and can pause anywhere.
    /// <para>Not here: files without -sSTANDALONE_WASM (they are missing then), EM_ASM and EM_JS, threads, main loops, WebGL.</para>
    /// </summary>
    public sealed class Emscripten
    {
        // Leaves functions of the module until an invoke catches it. A module sees none of it; the game does when nothing in the program catches it.
        sealed class Leave : Exception { }

        static WasmTrap Thrown()
        {
            return new WasmTrap(
                TrapKind.Exception,
                "the program threw an exception that it does not catch",
                new Leave()
            );
        }

        // In front of each C++ exception stand 24 bytes: its type at 4, its destructor at 8, at 12 one byte each for caught and thrown again, and at 16 the place that a catch sees.
        const int Head = 24,
            TypeAt = 4,
            DestructorAt = 8,
            FlagsAt = 12,
            AdjustedAt = 16,
            Caught = 1,
            Again = 256;
        const string Env = "env";

        readonly List<int> caught = new List<int>();
        int last,
            uncaught;

        // The program. An invoke can call a function of C# through the table, and then no module is its caller.
        Instance program;

        /// <summary>Gives a module what it imports. Functions of the game that you gave before stay.</summary>
        public Imports AddTo(Imports imports, Module module)
        {
            void Add(string name, string signature, HostFunction f)
            {
                imports.Add(Env, name, signature, c =>
                {
                    program = c.Caller ?? program;
                    return f(c);
                });
            }
            string[] names = module.ImportNames;
            for (int i = 0; i < names.Length; i += 2)
            {
                string name = names[i + 1];
                if (names[i] != Env)
                    continue;
                // invoke_vii(function, a, b): v for no result, then a letter for each argument.
                if (name.StartsWith("invoke_", StringComparison.Ordinal))
                {
                    int count = name.Length - 8;
                    Add(name, null, c => Invoke(c, count));
                }
                else if (name.StartsWith("__cxa_find_matching_catch_", StringComparison.Ordinal))
                {
                    int count = int.Parse(name.Substring(26)) - 2;
                    Add(name, null, c => Match(c, count));
                }
                // Files are not there: the number of the error is that of a system without them.
                else if (name.StartsWith("__syscall_", StringComparison.Ordinal))
                    Add(name, null, c => -52);
            }
            Add("_emscripten_throw_longjmp", ":", c => throw Thrown());
            Add("emscripten_notify_memory_growth", "i:", c => 0);
            // No: malloc gives 0 then. Memory grows with -sALLOW_MEMORY_GROWTH -sSTANDALONE_WASM.
            Add("emscripten_resize_heap", "i:i", c => 0);
            Add("emscripten_get_now", ":d", c =>
                Bits.Of(System.Diagnostics.Stopwatch.GetTimestamp() * (1000.0 / System.Diagnostics.Stopwatch.Frequency))
            );
            Add("emscripten_date_now", ":d", c => Bits.Of((DateTime.UtcNow.Ticks - 621355968000000000) / 10000.0));
            Add("_abort_js", ":", c => throw new WasmTrap(TrapKind.Trap, "the program called abort"));

            Add("llvm_eh_typeid_for", "i:i", c => c.Int(0));
            Add("__cxa_throw", "iii:", c =>
            {
                int head = c.Int(0) - Head;
                program.Memory.WriteInt(head + TypeAt, c.Int(1));
                program.Memory.WriteInt(head + DestructorAt, c.Int(2));
                program.Memory.WriteInt(head + AdjustedAt, 0);
                return Throw(c.Int(0));
            });
            Add("__cxa_rethrow", ":", c =>
            {
                Some();
                Flag(caught[caught.Count - 1], Again);
                return Throw(caught[caught.Count - 1]);
            });
            Add("__cxa_rethrow_primary_exception", "i:", c =>
            {
                if (c.Int(0) == 0)
                    return 0;
                Flag(c.Int(0), Again);
                return Throw(c.Int(0));
            });
            Add("__resumeException", "i:", c =>
            {
                if (last == 0)
                    last = c.Int(0);
                throw Thrown();
            });
            Add("__cxa_begin_catch", "i:i", c =>
            {
                int exception = c.Int(0);
                if ((program.Memory.ReadInt(exception - Head + FlagsAt) & 255) == 0)
                    uncaught--;
                Flag(exception, Caught);
                c.Spend(20);
                caught.Add(exception);
                return Calls.Call(Own("__cxa_get_exception_ptr"), exception);
            });
            Add("__cxa_end_catch", ":", c =>
            {
                Some();
                Calls.Call(Own("setThrew"), 0, 0);
                int exception = caught[caught.Count - 1];
                caught.RemoveAt(caught.Count - 1);
                last = 0;
                Calls.Call(Own("__cxa_decrement_exception_refcount"), exception);
                return 0;
            });
            Add("__cxa_uncaught_exceptions", ":i", c => uncaught);
            Add("__cxa_current_primary_exception", ":i", c =>
            {
                if (caught.Count == 0)
                    return 0;
                int exception = caught[caught.Count - 1];
                Calls.Call(Own("__cxa_increment_exception_refcount"), exception);
                return exception;
            });
            return imports;
        }

        Function Own(string name)
        {
            return program.Export(name) as Function
                ?? throw new WasmTrap(TrapKind.Unlinkable, "the program does not export " + name);
        }

        void Some()
        {
            if (caught.Count == 0)
                throw new WasmTrap(TrapKind.Trap, "no exception to go on with");
        }

        void Flag(int exception, int value)
        {
            int at = exception - Head + FlagsAt;
            program.Memory.WriteInt(at, program.Memory.ReadInt(at) & ~0xFFFF | value);
        }

        long Throw(int exception)
        {
            Calls.Call(Own("__cxa_increment_exception_refcount"), exception);
            last = exception;
            uncaught++;
            throw Thrown();
        }

        long Invoke(Call c, int count)
        {
            var table = program.Export("__indirect_function_table") as Table;
            int at = c.Int(0);
            Function f = table != null && (uint)at < (uint)table.Length ? table[at] : null;
            var arguments = new long[count];
            for (int i = 0; i < count; i++)
                arguments[i] = c.Long(i + 1);
            // An exception of C# is slow, some 10 microseconds and more.
            c.Spend(50);
            long stack = Calls.Call(Own("emscripten_stack_get_current"));
            try
            {
                return Calls.Call(f, arguments);
            }
            catch (WasmTrap e) when (e.InnerException is Leave)
            {
                c.Spend(10000);
                Calls.Call(Own("_emscripten_stack_restore"), stack);
                Calls.Call(Own("setThrew"), 1, 0);
                return 0;
            }
        }

        // Which catch of a function takes the exception: its place, and in a variable of the program the type that the catch names.
        long Match(Call c, int count)
        {
            Function give = Own("_emscripten_tempret_set");
            if (last == 0)
            {
                Calls.Call(give, 0);
                return 0;
            }
            int head = last - Head,
                type = program.Memory.ReadInt(head + TypeAt),
                found = type;
            program.Memory.WriteInt(head + AdjustedAt, last);
            for (int i = 0; i < count; i++)
            {
                int one = c.Int(i);
                if (one == 0 || one == type)
                    break;
                if (Calls.Call(Own("__cxa_can_catch"), one, type, head + AdjustedAt) == 0)
                    continue;
                found = one;
                break;
            }
            Calls.Call(give, found);
            return last;
        }
    }
}
