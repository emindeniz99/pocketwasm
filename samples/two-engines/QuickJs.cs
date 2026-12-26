// The same list for QuickJS, which comes as a .wasm file: quickjs.wasm of the npm package quickjs-wasi. All that C# knows of QuickJS is in this file; another engine needs another one like it.
using System;
using System.Collections.Generic;
using WasmCore.Scripts;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace WasmCore.Samples
{
    sealed class QuickJs : IScripts
    {
        Instance wasm;
#if WASM_NO_SNAPSHOTS
        bool isStopped;
#else
        // What it goes back to when a script had to be stopped: the state at the last Use.
        byte[] state;
#endif
        readonly Dictionary<string, Func<object[], object>> given = new Dictionary<string, Func<object[], object>>();
        Function isNumber,
            isString,
            isBool,
            number,
            truth,
            text,
            newNumber,
            newText,
            newTruth,
            newNull,
            free,
            take,
            give;

        /// <summary>Give a module what this adds, and WASI, and call its _initialize. Then <see cref="First"/>, or <see cref="Use"/> when it goes on from a saved state.</summary>
        public Imports AddTo(Imports imports)
        {
            return imports
                .Add("env", "host_call", null, Called)
                .Add("env", "host_interrupt", null, c => 0)
                .Add("env", "host_get_timezone_offset", null, c => 0)
                .Add("env", "host_promise_rejection", null, c => 0)
                // QuickJS asks here for the file of an import in a script. There is none: 0 makes a ReferenceError of it.
                .Add("env", "host_module_normalize", null, c => 0)
                .Add("env", "host_module_load", null, c => 0);
        }

        /// <summary>Starts QuickJS in a new instance.</summary>
        public void First(Instance instance)
        {
            instance.Call("qjs_init");
            Use(instance);
            foreach (string name in given.Keys)
                Tell(name);
        }

        /// <summary>Takes an instance in which QuickJS runs and knows the functions that were given.</summary>
        public void Use(Instance instance)
        {
            wasm = instance;
#if !WASM_NO_SNAPSHOTS
            state = wasm.Save();
#endif
            isNumber = wasm.Function("qjs_is_number");
            isString = wasm.Function("qjs_is_string");
            isBool = wasm.Function("qjs_is_bool");
            number = wasm.Function("qjs_get_float64");
            truth = wasm.Function("qjs_get_bool");
            text = wasm.Function("qjs_get_string_len");
            newNumber = wasm.Function("qjs_new_number");
            newText = wasm.Function("qjs_new_string");
            newTruth = wasm.Function("qjs_get_true");
            newNull = wasm.Function("qjs_get_null");
            free = wasm.Function("qjs_free_value");
            take = wasm.Function("wasm_malloc");
            give = wasm.Function("wasm_free");
        }

        public void Give(string name, Func<object[], object> function)
        {
            given[name] = function;
            if (wasm != null)
                Tell(name);
        }

        void Tell(string name)
        {
            long at = Put(name, out int length),
                f = wasm.Call("qjs_new_host_function", at, length, 0),
                global = wasm.Call("qjs_get_global");
            wasm.Call("qjs_set_prop_string", global, at, f);
            free.Call(f);
            free.Call(global);
            give.Call(at);
        }

        public object Run(string code)
        {
#if WASM_NO_SNAPSHOTS
            if (isStopped)
                throw new ScriptError("a script was stopped before, and without saved states QuickJS cannot go on");
#endif
            long at = Put(code, out int length),
                file = Put("script.js", out _);
            try
            {
                long r = wasm.Call("qjs_eval", at, length, file, 0);
                give.Call(at);
                give.Call(file);
                if (wasm.Call("qjs_is_exception", r) == 0)
                    return Plain(r, true);
                free.Call(r);
                throw new ScriptError(Text(wasm.Call("qjs_get_exception")));
            }
            catch (WasmTrap e)
            {
                // QuickJS stands in the middle of its work.
#if WASM_NO_SNAPSHOTS
                isStopped = true;
#else
                wasm.Restore(state);
                // Those that came after the state.
                foreach (string name in given.Keys)
                    Tell(name);
#endif
                throw new ScriptError(e.Kind == TrapKind.Limit ? "too much time" : e.Message);
            }
        }

        // A script calls a function: the place and length of its name, this, how many arguments, where they are.
        long Called(Call c)
        {
            int count = c.Int(3),
                list = c.Int(4);
            var a = new object[count];
            string name = c.Text(0);
            for (int i = 0; i < count; i++)
                a[i] = Plain(c.Memory.ReadInt(list + i * 4), false);
            try
            {
                object r = given[name](a);
                if (r is double x)
                    return newNumber.Call(Bits.Of(x));
                if (r is bool b)
                    return b ? newTruth.Call() : wasm.Call("qjs_get_false");
                return r is string s ? NewText(s) : newNull.Call();
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                long error = wasm.Call("qjs_new_error"),
                    message = NewText(e.Message),
                    key = Put("message", out _);
                wasm.Call("qjs_set_prop_string", error, key, message);
                free.Call(message);
                give.Call(key);
                free.Call(wasm.Call("qjs_throw", error));
                free.Call(error);
                // 0 tells QuickJS that the function threw.
                return 0;
            }
        }

        long NewText(string s)
        {
            long at = Put(s, out int length),
                r = newText.Call(at, length);
            give.Call(at);
            return r;
        }

        // Text with a 0 behind it, in memory that QuickJS manages.
        long Put(string s, out int length)
        {
            byte[] b = Utf8.Bytes(s + "\0");
            length = b.Length - 1;
            long at = take.Call(b.Length);
            wasm.Memory.Write((int)at, b);
            return at;
        }

        object Plain(long value, bool mine)
        {
            object r =
                isNumber.Call(value) != 0 ? Bits.Double(number.Call(value))
                : isBool.Call(value) != 0 ? truth.Call(value) != 0
                : isString.Call(value) != 0 ? Text(value, false)
                : (object)null;
            if (mine)
                free.Call(value);
            return r;
        }

        string Text(long value, bool mine = true)
        {
            long room = take.Call(4),
                at = text.Call(value, room);
            string r = Utf8.Text(wasm.Memory.Read((int)at, wasm.Memory.ReadInt((int)room)));
            wasm.Call("qjs_free_cstring", at);
            give.Call(room);
            if (mine)
                free.Call(value);
            return r;
        }
    }
}
