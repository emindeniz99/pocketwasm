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
                case "FULL": return isHigh ? 194654 : 200385;
                case "TINY": return isHigh ? 122706 : 130236;
                case "WASM_NO_VALIDATOR": return isHigh ? 12224 : 9344;
                case "WASM_NO_SIMD": return isHigh ? 11915 : 9688;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 181 : 258;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5218 : 3856;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 390 : 692;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24320 : 23811;
                case "WASM_NO_GC": return isHigh ? 19546 : 19045;
                case "WASM_NO_MEMORIES": return isHigh ? 2034 : 1913;
                case "WASM_NO_PIECES": return isHigh ? 1813 : 1700;
                case "WASM_NO_WASI": return isHigh ? 4805 : 3739;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7483 : 5087;
                case "WASM_NO_SAVED_START": return isHigh ? 2865 : 2159;
                case "WASM_NO_PAUSE": return isHigh ? 5903 : 6302;
                case "WASM_NO_STACKS": return isHigh ? 8441 : 6623;
                case "WASM_NO_JOIN": return isHigh ? 5648 : 4810;
                case "WASM_NO_SERVICES": return isHigh ? 24605 : 23654;
                case "WASM_NO_TRACES": return isHigh ? 3985 : 4002;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 21434 : 17288;
                case "WASM_NO_URL": return isHigh ? 3521 : 3383;
                case "WASM_NO_LOADER": return isHigh ? 3291 : 3575;
                case "WASM_LOWERED": return isHigh ? 3879 : 7136;
                case "WASM_ATOMICS": return isHigh ? 2484 : 3477;
                case "WASM_SIGNATURES": return isHigh ? 8445 : 6253;
                case "WASM_COMPONENTS": return isHigh ? 92508 : 99288;
                case "WASM_NO_ASYNC": return isHigh ? 19675 : 21350;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
