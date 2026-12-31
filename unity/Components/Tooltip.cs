#if !WASM_NO_BEHAVIOUR && !UNITY_EDITOR
using System;
using System.Diagnostics;

namespace PocketWasm
{
    // In a game [Tooltip] of these components is this one, and the compiler leaves out each use of it. Unity's would keep all their texts in the game, 1.7 KB for nothing. In the editor it is Unity's.
    [Conditional("UNITY_EDITOR")]
    sealed class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string text) { }
    }
}
#endif
