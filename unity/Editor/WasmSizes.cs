// Written by tools/sizes.py of the repository. Do not edit.
namespace WasmCore.Editor
{
    static class WasmSizes
    {
        /// <summary>What a part adds to the download of a phone, in bytes: with the stripping level High, and with Minimal.</summary>
        public static int Of(string symbol, bool isHigh)
        {
            switch (symbol)
            {
                case "FULL": return isHigh ? 194122 : 199689;
                case "TINY": return isHigh ? 122106 : 129856;
                case "WASM_NO_VALIDATOR": return isHigh ? 11617 : 9748;
                case "WASM_NO_SIMD": return isHigh ? 11678 : 10415;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 545 : 78;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5383 : 3306;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 457 : 147;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24276 : 24189;
                case "WASM_NO_GC": return isHigh ? 19297 : 18783;
                case "WASM_NO_MEMORIES": return isHigh ? 1900 : 1724;
                case "WASM_NO_PIECES": return isHigh ? 2285 : 1563;
                case "WASM_NO_WASI": return isHigh ? 4902 : 3419;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7144 : 5822;
                case "WASM_NO_SAVED_START": return isHigh ? 2268 : 1834;
                case "WASM_NO_PAUSE": return isHigh ? 5576 : 5578;
                case "WASM_NO_STACKS": return isHigh ? 7790 : 5799;
                case "WASM_NO_JOIN": return isHigh ? 6041 : 4221;
                case "WASM_NO_SERVICES": return isHigh ? 25094 : 24262;
                case "WASM_NO_TRACES": return isHigh ? 3770 : 3617;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 21146 : 18428;
                case "WASM_NO_URL": return isHigh ? 3592 : 3271;
                case "WASM_NO_LOADER": return isHigh ? 3730 : 3260;
                case "WASM_ATOMICS": return isHigh ? 2639 : 4017;
                case "WASM_SIGNATURES": return isHigh ? 8806 : 5969;
                case "WASM_GUESTS": return isHigh ? 35564 : 39017;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 7890 : 8200;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 24228 : 25793;
                case "WASM_COMPONENTS": return isHigh ? 91398 : 98134;
                case "WASM_NO_ASYNC": return isHigh ? 19567 : 20880;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
