// Plays the tests of a script and writes what happened, one line of JSON for each event. check.mjs starts it and compares.
//   check core PLAN MODULE    the module on WasmCore
//   check engine PLAN MODULES the JavaScript text on the JavaScript engine in C#
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using WasmCore;
using WasmCore.Scripts;

static class Check
{
	static readonly List<string> lines = new List<string>();

	static JsonNode Wire(object v)
	{
		if (v is double d) return double.IsFinite(d) && !(d == 0 && double.IsNegative(d)) ? JsonValue.Create(d) : new JsonObject { ["number"] = double.IsNaN(d) ? "NaN" : d == 0 ? "-0" : d > 0 ? "Infinity" : "-Infinity" };
		if (v is byte[] b) return new JsonObject { ["bytes"] = Convert.ToBase64String(b) };
		return v is string s ? JsonValue.Create(s) : v is bool t ? JsonValue.Create(t) : null;
	}

	static object Plain(JsonNode n)
	{
		if (n == null) return null;
		if (n is JsonObject o)
		{
			if (o["bytes"] != null) return Convert.FromBase64String((string)o["bytes"]);
			switch ((string)o["number"]) { case "NaN": return double.NaN; case "-0": return -0.0; case "Infinity": return double.PositiveInfinity; default: return double.NegativeInfinity; }
		}
		switch (n.GetValueKind()) { case JsonValueKind.True: return true; case JsonValueKind.False: return false; case JsonValueKind.String: return (string)n; default: return (double)n; }
	}

	static void Write(string what, params object[] values)
	{
		var all = new JsonArray { JsonValue.Create(what) };
		foreach (object v in values) all.Add(Wire(v));
		lines.Add(all.ToJsonString());
	}

	static void Play(JsonNode plan, JsonNode test, Func<Dictionary<string, Func<object[], object>>, Script> start)
	{
		var asked = new Queue<object>();
		var game = new Dictionary<string, Func<object[], object>>();
		foreach (var one in test["game"].AsObject())
		{
			string name = one.Key;
			JsonArray answers = one.Value.AsArray();
			int count = 0, id = plan["later"][name] == null ? -1 : (int)plan["later"][name];
			game[name] = a =>
			{
				if (id >= 0) { asked.Enqueue(a[id]); a = (object[])a.Clone(); a[id] = null; }
				var event_ = new object[a.Length + 1];
				event_[0] = name; a.CopyTo(event_, 1);
				Write("game", event_);
				JsonNode r = answers.Count == 0 ? null : answers[Math.Min(count++, answers.Count - 1)];
				if (r is JsonObject o && o["error"] != null) throw new Exception((string)o["error"]);
				return Plain(r);
			};
		}
		Script script = null;
		double clock = (double)plan["clock"];
		void Try(Func<object> act)
		{
			try { object r = act(); Write("gives", r); }
			catch (ScriptException e) { Write("throws", e.Name, e.Message); }
			catch (WasmTrap e) { Write("breaks", e.Kind.ToString(), e.Message); }
			catch (InvalidOperationException e) { Write("breaks", "Stopped", e.Message); }
		}
		Write("test", (string)test["name"]);
		Try(() =>
		{
			script = start(game);
			script.Log = (level, line) => Write("log", level, line);
			script.Unhandled = e => Write("unhandled", e.Name, e.Message);
			script.Clock = () => clock + script.Time;
			return null;
		});
		foreach (JsonNode step in test["steps"].AsArray())
		{
			Write("step");
			if (script == null) break;
			if (step["call"] != null)
			{
				var a = new List<object>();
				foreach (JsonNode one in step["with"].AsArray()) a.Add(Plain(one));
				Try(() => script.Call((string)step["call"], a.ToArray()));
			}
			else if (step["wait"] != null) // In steps of a second, as a game does it: what one Advance may take has an end.
				Try(() => { double end = script.Time + (double)step["wait"]; while (script.Time < end) script.Advance(Math.Min(1000, end - script.Time)); return null; });
			else if (asked.Count == 0) Write("breaks", "Test", "nobody asked");
			else Try(() => { script.Answer(asked.Dequeue(), Plain(step["answer"])); return null; });
		}
	}

	static int Main(string[] a)
	{
		JsonNode plan = JsonNode.Parse(File.ReadAllText(a[1]));
		Func<Dictionary<string, Func<object[], object>>, Script> start;
		if (a[0] == "core")
		{
			var module = new Module(File.ReadAllBytes(a[2]));
			if (Array.IndexOf(module.ImportNames, "scriptc") >= 0) start = game => new ScriptcScript(module, game);
			else start = game => new JzScript(module, game);
		}
		else
		{
#if OWN_ENGINE
			JsonNode modules = JsonNode.Parse(File.ReadAllText(a[2]));
			start = game => new EngineScript(modules, (string)plan["prelude"], game);
#else
			Console.Error.WriteLine("this program was built without the JavaScript engine"); return 2;
#endif
		}
		foreach (JsonNode test in plan["tests"].AsArray()) Play(plan, test, start);
		Console.WriteLine(string.Join("\n", lines));
		return 0;
	}
}
