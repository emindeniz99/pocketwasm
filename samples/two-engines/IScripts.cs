using System;

namespace WasmCore.Samples
{
    /// <summary>What a game needs of a script engine. Values are null, bool, double and string.</summary>
    interface IScripts
    {
        /// <summary>Gives scripts a function of C#. An exception in it becomes an Error of the script.</summary>
        void Give(string name, Func<object[], object> function);

        /// <summary>Runs a script and gives its last value.</summary>
        object Run(string code);
    }

    /// <summary>A script threw an error that it does not catch, or needed too much time.</summary>
    sealed class ScriptError : Exception
    {
        public ScriptError(string message)
            : base(message) { }
    }
}
