// What the game offers to scripts. This list exists once, for each engine.
using System;
using System.Collections.Generic;

/// <summary>What a game needs of a script engine. Values are null, bool, double and string.</summary>
interface IScripts
{
	/// <summary>Gives scripts a function of C#. An exception in it becomes an Error of the script.</summary>
	void Give(string name, Func<object[], object> function);
	/// <summary>Runs a script and gives its last value.</summary>
	object Run(string code);
}

/// <summary>A script threw an error that it does not catch, or needed too much time.</summary>
sealed class ScriptError : Exception { public ScriptError(string message) : base(message) { } }

sealed class Game
{
	public readonly List<string> Log = new List<string>();
	double gold = 100;
	uint seed = 12345;

	public void GiveTo(IScripts scripts)
	{
		scripts.Give("log", a => { Log.Add((string)a[0]); return null; });
		scripts.Give("gold", a => gold);
		scripts.Give("pay", a =>
		{
			var price = (double)a[0];
			if (price > gold) throw new InvalidOperationException("not enough gold: " + gold);
			return gold -= price;
		});
		scripts.Give("random", a => { seed = seed * 1664525 + 1013904223; return Math.Floor((seed >> 8) / 16777216.0 * (double)a[0]); });
	}
}
