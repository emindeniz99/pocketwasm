using System;
using System.Collections.Generic;
using WasmCore;

namespace WasmCore.Scripts
{
	/// <summary>An error of a script that it did not catch, such as a TypeError or its own throw. The script can go on. A <see cref="WasmTrap"/> is the other case: a limit or a fault, after which it cannot.</summary>
	public sealed class ScriptException : Exception
	{
		/// <summary>The class of the error in the script.</summary>
		public readonly string Name;
		public ScriptException(string name, string message) : base(message) { Name = name; }
	}

	/// <summary>A script that tools/scripts made into a module, and the functions of the game that it can call. For one thread at a time.
	/// Values are null, bool, double, string and byte[]; what game.d.ts calls a list or an object is a string with JSON.</summary>
	public abstract class Script
	{
		sealed class Timer { public double Id, Due; }

		// What stands for undefined: a function of the game threw.
		protected static readonly object Undefined = new object();

		readonly Dictionary<string, Func<object[], object>> game;
		readonly List<Timer> timers = new List<Timer>();
		string error;
		ScriptException failed;
		// Questions of a script get numbers that begin somewhere else each time: an answer for the one before must not fit this one. Below 2^53, so that a double holds them.
		readonly double first = ((uint)Guid.NewGuid().GetHashCode() & 0xFFFFFFF) * 1048576.0 + 1;

		/// <summary>Gets what console.log writes: log, warn or error, and the line.</summary>
		public Action<string, string> Log;
		/// <summary>Gets errors that no caller sees, such as one after an await. Without it, the call in which they happen throws them.</summary>
		public Action<ScriptException> Unhandled;
		/// <summary>The time for Date, in milliseconds since 1970. Give the time of your server when an event depends on it. Without it, the clock of the device.</summary>
		public Func<double> Clock;
		/// <summary>How many timers can run in one <see cref="Advance"/>. The others wait for the next one, as they do when the first ones took the steps of a whole call.</summary>
		public int TimersAtOnce = 1000;
		/// <summary>How many timers can wait.</summary>
		public int TimersWaiting = 10000;

		/// <summary>The milliseconds that <see cref="Advance"/> got so far.</summary>
		public double Time { get; private set; }

		protected Script(Dictionary<string, Func<object[], object>> game) { this.game = game ?? throw new ArgumentNullException(nameof(game)); }

		/// <summary>Calls a function that the script exports. That of an async function returns null at its first await.</summary>
		/// <exception cref="ScriptException">The script threw.</exception>
		/// <exception cref="WasmTrap">The script reached a limit or broke. Take a new one.</exception>
		public object Call(string name, params object[] arguments)
		{
			object r = Run(name, arguments);
			ScriptException e = failed;
			failed = null;
			if (e == null) return r;
			if (r == Undefined || Unhandled == null) throw e;
			Unhandled(e);
			return r;
		}

		/// <summary>Gives the answer that a script waits for. The id is the last argument that the function of the game got where game.d.ts says Promise, or the one in the place of a callback.</summary>
		public void Answer(object id, object value = null) { Call("$answer", id, value); }

		/// <summary>Whether the script reached a limit or broke. It is of no use any more.</summary>
		public bool IsBroken { get; protected set; }

		// The steps that the script took so far, and those that one call may take. Work: what Host did for it since somebody asked, for which it has to pay.
		protected long Steps, Work;
		protected virtual long MostSteps { get { return long.MaxValue; } }

		/// <summary>Lets time pass for setTimeout and setInterval. Call it in each frame or each second, with 0 while the game stands still.</summary>
		/// <exception cref="ScriptException">A timer threw, and there is no <see cref="Unhandled"/>. The others have run all the same.</exception>
		public void Advance(double milliseconds)
		{
			double end = Time + milliseconds;
			long steps = Steps;
			ScriptException thrown = null;
			try
			{
				for (int count = 0; count < TimersAtOnce && Steps - steps < MostSteps; count++)
				{
					Timer next = null;
					foreach (Timer one in timers) if (one.Due <= end && (next == null || one.Due < next.Due)) next = one;
					if (next == null) break;
					Steps += timers.Count;
					timers.Remove(next);
					Time = Math.Max(Time, next.Due);
					Run("$answer", new object[] { next.Id, null });
					ScriptException e = failed;
					failed = null;
					if (e == null) continue;
					if (Unhandled != null) Unhandled(e); else thrown = thrown ?? e;
				}
			}
			finally { Time = end; }
			if (thrown != null) throw thrown;
		}

		/// <summary>Runs an export of the module.</summary>
		protected abstract object Run(string name, object[] arguments);

		// What a module says that no compiler of tools/scripts makes.
		protected static WasmTrap Strange(string what) { return new WasmTrap(TrapKind.Unlinkable, "no script of tools/scripts: " + what); }

		// An import has the name of a function, a mark, and how many arguments it takes. Says at the start what is missing or wrong, and not in the middle of an event.
		protected string Check(string import, char mark, out int count)
		{
			int end = import.LastIndexOf(mark);
			count = 0;
			for (int i = end + 1; i < import.Length; i++) count = import[i] >= '0' && import[i] <= '9' && count < 1000 ? count * 10 + import[i] - '0' : 1000;
			if (end < 1 || end == import.Length - 1 || count >= 1000) throw Strange("it imports " + (import.Length > 100 ? import.Substring(0, 100) : import));
			string function = import.Substring(0, end);
			// Those of the glue. Where $ is not allowed, a _ stands for it.
			if (mark == '_' && function[0] == '_') function = "$" + function.Substring(1);
			if (function[0] == '$')
			{
				if (count != (function == "$after" || function == "$fail" || function == "$log" ? 2 : function == "$cancel" ? 1 : function == "$error" || function == "$first" ? 0 : -1)) throw Strange("it imports " + import);
			}
			else if (!game.ContainsKey(function)) throw new WasmTrap(TrapKind.Unlinkable, "the script needs a function of the game that is not there: " + function);
			return function;
		}

		static T As<T>(object value) { return value is T right ? right : throw new WasmTrap(TrapKind.Trap, "no script of tools/scripts: its glue got " + (value ?? "null")); }

		/// <summary>Does what the module asks of C#.</summary>
		protected object Host(string name, object[] a)
		{
			switch (name)
			{
				case "$after":
					if (timers.Count >= TimersWaiting) throw new WasmTrap(TrapKind.Limit, "too many timers");
					timers.Add(new Timer { Id = As<double>(a[0]), Due = Time + As<double>(a[1]) });
					return null;
				case "$cancel":
					{
						double id = As<double>(a[0]);
						Work += timers.Count;
						for (int i = 0; i < timers.Count; i++) if (timers[i].Id == id) { timers.RemoveAt(i); break; }
						return null;
					}
				case "$first": return first;
				case "$error": return error;
				case "$fail":
					if (failed == null) failed = new ScriptException(As<string>(a[0]), As<string>(a[1]));
					return null;
				case "$log": { string level = As<string>(a[0]), line = As<string>(a[1]); Log?.Invoke(level, line); return null; }
			}
			try
			{
				object r = game[name](a);
				return r == null || r is bool || r is string || r is byte[] ? r : Number(r);
			}
			// The script gets it as an Error that it can catch, also when another module behind the function reached its limit. A trap of the script itself, which the function called, ends it.
			catch (Exception e) when (!(e is WasmTrap && IsBroken)) { error = e.Message; return Undefined; }
		}

		protected double Now() { return Clock != null ? Clock() : (DateTime.UtcNow.Ticks - 621355968000000000) / 10000.0; }

		protected static double Number(object value)
		{
			switch (value)
			{
				case double d: return d;
				case int i: return i;
				case float f: return f;
				case long l:
					if (l > 1L << 53 || l < -(1L << 53)) throw new ArgumentException("a script cannot hold the number " + l + " exactly: give it as a text");
					return l;
				default: throw new ArgumentException("not a number: " + (value ?? "null"));
			}
		}
	}
}
