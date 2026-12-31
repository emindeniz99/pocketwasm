using System;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Samples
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
