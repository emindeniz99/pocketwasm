using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("WasmCore.Editor")]

namespace WasmCore
{
    /// <summary>A .wasm file of the project, as an asset.</summary>
    public sealed class WasmFile : ScriptableObject
    {
        // Not in the Inspector: it would show each byte.
        [SerializeField, HideInInspector]
        internal byte[] bytes = new byte[0];

        // The editor has read and checked it, so the game need not do it again at each start.
        [SerializeField, HideInInspector]
        internal bool isChecked = false;

        /// <summary>The file, for <c>new Module(file.Bytes)</c>.</summary>
        public byte[] Bytes
        {
            get { return bytes; }
        }
    }
}
