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

		/// <summary>Gets what console.log writes: log, warn or error, and the line.</summary>
		public Action<string, string> Log;
		/// <summary>Gets errors that no caller sees, such as one after an await. Without it, the call in which they happen throws them.</summary>
		public Action<ScriptException> Unhandled;
		/// <summary>The time for Date, in milliseconds since 1970. Give the time of your server when an event depends on it. Without it, the clock of the device.</summary>
		public Func<double> Clock;
		/// <summary>How many timers can run in one <see cref="Advance"/>. The others wait for the next one.</summary>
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

		/// <summary>Lets time pass for setTimeout and setInterval. Call it in each frame or each second, with 0 while the game stands still.</summary>
		public void Advance(double milliseconds)
		{
			double end = Time + milliseconds;
			for (int count = 0; count < TimersAtOnce; count++)
			{
				Timer first = null;
				foreach (Timer one in timers) if (one.Due <= end && (first == null || one.Due < first.Due)) first = one;
				if (first == null) break;
				timers.Remove(first);
				Time = Math.Max(Time, first.Due);
				Answer(first.Id);
			}
			Time = end;
		}

		/// <summary>Runs an export of the module.</summary>
		protected abstract object Run(string name, object[] arguments);

		// Says at the start what is missing, and not in the middle of an event.
		protected void Check(string function)
		{
			if (function[0] != '$' && !game.ContainsKey(function)) throw new WasmTrap(TrapKind.Unlinkable, "the script needs a function of the game that is not there: " + function);
		}

		/// <summary>Does what the module asks of C#.</summary>
		protected object Host(string name, object[] a)
		{
			switch (name)
			{
				case "$after":
					if (timers.Count >= TimersWaiting) throw new WasmTrap(TrapKind.Limit, "too many timers");
					timers.Add(new Timer { Id = (double)a[0], Due = Time + (double)a[1] });
					return null;
				case "$cancel":
					for (int i = 0; i < timers.Count; i++) if (timers[i].Id == (double)a[0]) { timers.RemoveAt(i); break; }
					return null;
				case "$error": return error;
				case "$fail":
					if (failed == null) failed = new ScriptException((string)a[0], (string)a[1]);
					return null;
				case "$log": Log?.Invoke((string)a[0], (string)a[1]); return null;
			}
			try { return game[name](a); }
			// The script gets it as an Error that it can catch.
			catch (Exception e) when (!(e is WasmTrap)) { error = e.Message; return Undefined; }
		}

		protected double Now() { return Clock != null ? Clock() : (DateTime.UtcNow.Ticks - 621355968000000000) / 10000.0; }

		protected static double Number(object value)
		{
			switch (value)
			{
				case double d: return d;
				case int i: return i;
				case float f: return f;
				case long l: return l;
				default: throw new ArgumentException("not a number: " + (value ?? "null"));
			}
		}
	}
}
