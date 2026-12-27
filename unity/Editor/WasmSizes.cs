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
                case "FULL": return isHigh ? 193550 : 197334;
                case "TINY": return isHigh ? 110567 : 117898;
                case "WASM_NO_VALIDATOR": return isHigh ? 12601 : 11289;
                case "WASM_NO_SIMD": return isHigh ? 11933 : 11443;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1343 : 807;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5539 : 3780;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 469 : 20;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22887 : 23992;
                case "WASM_NO_GC": return isHigh ? 18039 : 18724;
                case "WASM_NO_MEMORIES": return isHigh ? 2247 : 1642;
                case "WASM_NO_PIECES": return isHigh ? 1129 : 1031;
                case "WASM_NO_WASI": return isHigh ? 6040 : 3483;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 9182 : 6892;
                case "WASM_NO_SAVED_START": return isHigh ? 2245 : 1926;
                case "WASM_NO_PAUSE": return isHigh ? 10564 : 9410;
                case "WASM_NO_STACKS": return isHigh ? 8192 : 6576;
                case "WASM_NO_JOIN": return isHigh ? 7110 : 5066;
                case "WASM_NO_SERVICES": return isHigh ? 15600 : 15754;
                case "WASM_NO_FILES": return isHigh ? 11347 : 9124;
                case "WASM_NO_TRACES": return isHigh ? 4688 : 3612;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 837 : 860;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 25154 : 20120;
                case "WASM_NO_URL": return isHigh ? 7467 : 4995;
                case "WASM_NO_LOADER": return isHigh ? 5600 : 4747;
                case "WASM_LOWERED": return isHigh ? 6567 : 7115;
                case "WASM_ATOMICS": return isHigh ? 2316 : 3607;
                case "WASM_BROWSER": return isHigh ? 676 : 795;
                case "WASM_SIGNATURES": return isHigh ? 8589 : 6949;
                case "WASM_GUESTS": return isHigh ? 44734 : 51730;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 16666 : 19737;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 24725 : 26502;
                case "WASM_COMPONENTS": return isHigh ? 92834 : 100198;
                case "WASM_NO_ASYNC": return isHigh ? 20424 : 21237;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
