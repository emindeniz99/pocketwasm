// Lua 5.4 as Emscripten builds it, for speed.sh and profile.sh: app lua.wasm [-profile OUT]. Prints for each program its name, the best time in milliseconds and the result, which has to be the same everywhere.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;

static partial class Engine
{
    sealed class LongJump : Exception { }

    static readonly string[] Programs =
    {
        "fib",
        "local function fib(n) if n < 2 then return n end return fib(n - 1) + fib(n - 2) end return fib(22)",
        "loop",
        "local s = 0 for i = 1, 300000 do s = (s + i * 7) % 1000003 end return s",
        "tables",
        "local t = {} for i = 1, 5000 do t[i] = { x = i, y = i * 2 } end local s = 0 for _, o in ipairs(t) do s = s + o.x + o.y end return s",
        "methods",
        "local V = {} V.__index = V function V.new(x, y) return setmetatable({ x = x, y = y }, V) end function V:add(o) return V.new(self.x + o.x, self.y + o.y) end local p, q = V.new(0, 0), V.new(1, 2) for i = 1, 10000 do p = p:add(q) end return p.x + p.y",
        "text",
        "local t = {} for i = 1, 2000 do t[#t + 1] = string.format('%d:%s', i, ('x'):rep(i % 7)) end local n = 0 for w in table.concat(t, ' '):gmatch('%d+:x*') do n = n + #w end return n",
        "sort",
        "local t, x = {}, 7 for i = 1, 3000 do x = (x * 1103515245 + 12345) % 2147483648 t[i] = x end table.sort(t, function(a, b) return a < b end) return t[1500]",
        "closures",
        "local s = 0 for i = 1, 10000 do local f = function(k) s = s + i * k end f(2) end return s",
        "errors",
        "local n = 0 for i = 1, 500 do local ok, e = pcall(function() error({ i }) end) n = n + e[1] end return n",
        "coroutines",
        "local co = coroutine.wrap(function() for i = 1, 5000 do coroutine.yield(i) end return 0 end) local s = 0 while true do local x = co() if x == 0 then break end s = s + x end return s",
        // No time that matters: whether all is right.
        "150 pcalls inside each other",
        "local function deep(n) if n == 0 then return 0 end local ok, v = pcall(deep, n - 1) return ok and v + 1 or v end return deep(150)",
        "an error",
        "return nothing.at",
        "too deep",
        "local function f(n) return 1 + f(n + 1) end local ok, e = pcall(f, 1) return tostring(ok) .. e:sub(1, 40)",
    };

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Module module = Made(File.ReadAllBytes(a[0]));
        Instance lua = null;
        var imports = new Imports { MissingFunctionsTrap = true };
        imports
            .Add("env", "_emscripten_throw_longjmp", null, c => throw new LongJump())
            .Add("env", "invoke_vii", null, c =>
            {
                long stack = lua.Call("stackSave");
                try
                {
                    ((Table)lua.Export("__indirect_function_table"))[c.Int(0)].Call(c.Int(1), c.Int(2));
                }
                catch (LongJump)
                {
                    lua.Call("stackRestore", stack);
                    lua.Call("setThrew", 1, 0);
                }
                return 0;
            });
        foreach (string name in module.ImportNames)
            if (name == "emscripten_date_now")
                imports.Add("env", name, null, c => Bits.Of(0.0));
        imports
            .Add("env", "emscripten_resize_heap", null, c => 0)
            .Add("wasi_snapshot_preview1", "environ_sizes_get", null, c =>
            {
                c.Memory.WriteInt(c.Int(0), 0);
                c.Memory.WriteInt(c.Int(1), 0);
                return 0;
            })
            .Add("wasi_snapshot_preview1", "environ_get", null, c => 0);
        lua = new Instance(module, imports);
        lua.Call("__wasm_call_ctors");
        long state = lua.Call("luaL_newstate");
        lua.Call("luaL_openlibs", state);
        for (int p = 0; p < Programs.Length; p += 2)
        {
            byte[] b = Encoding.UTF8.GetBytes(Programs[p + 1] + "\0");
            int at = (int)lua.Call("malloc", b.Length);
            lua.Memory.Write(at, b);
            double best = 1e9;
            string result = "";
            for (int i = 0; i < (a.Length > 1 ? 1 : 7); i++)
            {
                lua.Call("lua_settop", state, 0);
                var w = Stopwatch.StartNew();
                try
                {
                    if (lua.Call("luaL_loadstring", state, at) == 0)
                        lua.Call("lua_pcallk", state, 0, 1, 0, 0, 0);
                }
                catch (WasmTrap e)
                {
                    result = e.Message;
                    break;
                }
                best = Math.Min(best, w.Elapsed.TotalMilliseconds);
                long text = lua.Call("lua_tolstring", state, -1, 0);
                int length = 0;
                while (lua.Memory[(int)text + length] != 0)
                    length++;
                result = lua.Memory.Text((int)text, length);
            }
            Console.WriteLine("Lua " + Programs[p] + "\t" + best.ToString("F3") + "\t" + result);
        }
#if WASM_PROFILE
        File.WriteAllText(a[2], lua.Profile());
#endif
        return 0;
    }
}
