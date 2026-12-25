// The same list for QuickJS, which comes as a .wasm file: quickjs.wasm of the npm package quickjs-wasi. All that C# knows of QuickJS is in this file; another engine needs another one like it.
using System;
using System.Collections.Generic;
using System.Text;
using WasmCore;

sealed class QuickJs : IScripts
{
	readonly Instance wasm;
	readonly byte[] state;
	readonly Dictionary<string, Func<object[], object>> given = new Dictionary<string, Func<object[], object>>();
	readonly Function isNumber, isString, isBool, number, truth, text, newNumber, newText, newTruth, newNull, free, take, give;

	/// <param name="state">The state of another one of the same module, from <see cref="Save"/>: starting from it is faster.</param>
	public QuickJs(Module module, byte[] state = null)
	{
		var imports = new Imports { MissingFunctionsTrap = true }.Add("env", "host_call", null, Called);
		imports.Add("env", "host_interrupt", null, c => 0).Add("env", "host_get_timezone_offset", null, c => 0).Add("env", "host_promise_rejection", null, c => 0);
		new Wasi().AddTo(imports, module);
		// Fuel: some tenths of a second. It is the same on each device, a time in milliseconds is not.
		var store = new Store(new Limits { Fuel = 200000000, Bytes = 64 << 20 });
		if (state != null) wasm = Instance.Continue(state, module, imports, store);
		else
		{
			wasm = new Instance(module, imports, store);
			wasm.Call("_initialize");
			wasm.Call("qjs_init");
		}
		this.state = state ?? wasm.Save();
		isNumber = wasm.Function("qjs_is_number"); isString = wasm.Function("qjs_is_string"); isBool = wasm.Function("qjs_is_bool");
		number = wasm.Function("qjs_get_float64"); truth = wasm.Function("qjs_get_bool"); text = wasm.Function("qjs_get_string_len");
		newNumber = wasm.Function("qjs_new_number"); newText = wasm.Function("qjs_new_string"); newTruth = wasm.Function("qjs_get_true"); newNull = wasm.Function("qjs_get_null");
		free = wasm.Function("qjs_free_value"); take = wasm.Function("wasm_malloc"); give = wasm.Function("wasm_free");
	}

	public byte[] Save() { return wasm.Save(); }

	public void Give(string name, Func<object[], object> function)
	{
		given[name] = function;
		long at = Put(name, out int length), f = wasm.Call("qjs_new_host_function", at, length, 0), global = wasm.Call("qjs_get_global");
		wasm.Call("qjs_set_prop_string", global, at, f);
		free.Call(f); free.Call(global); give.Call(at);
	}

	public object Run(string code)
	{
		long at = Put(code, out int length), file = Put("script.js", out _);
		try
		{
			long r = wasm.Call("qjs_eval", at, length, file, 0);
			give.Call(at); give.Call(file);
			if (wasm.Call("qjs_is_exception", r) == 0) return Plain(r, true);
			free.Call(r);
			throw new ScriptError(Text(wasm.Call("qjs_get_exception")));
		}
		catch (WasmTrap e)
		{
			// QuickJS stands in the middle of its work. Its functions of C# are part of the state, so give them again.
			wasm.Restore(state);
			foreach (string name in new List<string>(given.Keys)) Give(name, given[name]);
			throw new ScriptError(e.Kind == TrapKind.Limit ? "too much time" : e.Message);
		}
	}

	// A script calls a function: the place and length of its name, this, how many arguments, where they are.
	long Called(Call c)
	{
		int count = c.Int(3), list = c.Int(4);
		var a = new object[count];
		string name = c.Text(0);
		for (int i = 0; i < count; i++) a[i] = Plain(BitConverter.ToInt32(c.Memory.Slice(list + i * 4, 4)), false);
		try
		{
			object r = given[name](a);
			if (r is double x) return newNumber.Call(Bits.Of(x));
			if (r is bool b) return b ? newTruth.Call() : wasm.Call("qjs_get_false");
			return r is string s ? NewText(s) : newNull.Call();
		}
		catch (Exception e) when (!(e is WasmTrap))
		{
			long error = wasm.Call("qjs_new_error"), message = NewText(e.Message), key = Put("message", out _);
			wasm.Call("qjs_set_prop_string", error, key, message);
			free.Call(message); give.Call(key);
			free.Call(wasm.Call("qjs_throw", error));
			free.Call(error);
			// 0 tells QuickJS that the function threw.
			return 0;
		}
	}

	long NewText(string s)
	{
		long at = Put(s, out int length), r = newText.Call(at, length);
		give.Call(at);
		return r;
	}

	// Text with a 0 behind it, in memory that QuickJS manages.
	long Put(string s, out int length)
	{
		byte[] b = Encoding.UTF8.GetBytes(s);
		length = b.Length;
		long at = take.Call(length + 1);
		Span<byte> to = wasm.Memory.Slice((int)at, length + 1);
		b.CopyTo(to);
		to[length] = 0;
		return at;
	}

	object Plain(long value, bool mine)
	{
		object r = isNumber.Call(value) != 0 ? Bits.Double(number.Call(value)) : isBool.Call(value) != 0 ? truth.Call(value) != 0 : isString.Call(value) != 0 ? Text(value, false) : (object)null;
		if (mine) free.Call(value);
		return r;
	}

	string Text(long value, bool mine = true)
	{
		long room = take.Call(4), at = text.Call(value, room);
		string r = wasm.Memory.Text((int)at, BitConverter.ToInt32(wasm.Memory.Slice((int)room, 4)));
		wasm.Call("qjs_free_cstring", at);
		give.Call(room);
		if (mine) free.Call(value);
		return r;
	}
}
