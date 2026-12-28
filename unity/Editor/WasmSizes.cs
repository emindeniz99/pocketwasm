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
                case "FULL": return isHigh ? 224099 : 230567;
                case "TINY": return isHigh ? 167459 : 172181;
                case "WASM_NO_VALIDATOR": return isHigh ? 9119 : 9188;
                case "WASM_NO_SIMD": return isHigh ? 9833 : 9779;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 479 : 943;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 3695 : 4182;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 411 : 757;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22383 : 24968;
                case "WASM_NO_GC": return isHigh ? 16267 : 17310;
                case "WASM_NO_MEMORIES": return isHigh ? 1191 : 2229;
                case "WASM_NO_PIECES": return isHigh ? 6235 : 7532;
                case "WASM_NO_LOWERED": return isHigh ? 5389 : 5786;
                case "WASM_NO_WASI": return isHigh ? 3241 : 3854;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6716 : 7413;
                case "WASM_NO_SAVED_START": return isHigh ? 1979 : 2792;
                case "WASM_NO_PAUSE": return isHigh ? 30781 : 33013;
                case "WASM_NO_STACKS": return isHigh ? 7054 : 7662;
                case "WASM_NO_JOIN": return isHigh ? 3825 : 5242;
                case "WASM_NO_SERVICES": return isHigh ? 35661 : 36902;
                case "WASM_NO_FILES": return isHigh ? 7849 : 8733;
                case "WASM_NO_TRACES": return isHigh ? 3120 : 4285;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 444 : 1104;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 47079 : 31319;
                case "WASM_NO_URL": return isHigh ? 28193 : 29110;
                case "WASM_NO_HTTP": return isHigh ? 22905 : 24182;
                case "WASM_NO_LOADER": return isHigh ? 4762 : 5244;
                case "WASM_ATOMICS": return isHigh ? 2421 : 1613;
                case "WASM_BROWSER": return isHigh ? 788 : 316;
                case "WASM_SIGNATURES": return isHigh ? 11031 : 7100;
                case "WASM_GUESTS": return isHigh ? 49324 : 51448;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 18460 : 21832;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26722 : 25866;
                case "WASM_FAST_JAVASCRIPT": return isHigh ? 206662 : 204691;
                case "WASM_FAST_LUA": return isHigh ? 181149 : 178150;
                case "WASM_COMPILED": return isHigh ? 3718 : 10211;
                case "WASM_COMPONENTS": return isHigh ? 95125 : 103338;
                case "WASM_NO_ASYNC": return isHigh ? 19125 : 23791;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
