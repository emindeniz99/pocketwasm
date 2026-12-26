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
                case "FULL": return isHigh ? 179024 : 184304;
                case "TINY": return isHigh ? 107884 : 116711;
                case "WASM_NO_VALIDATOR": return isHigh ? 11062 : 9881;
                case "WASM_NO_SIMD": return isHigh ? 10127 : 9451;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1283 : 718;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5705 : 4904;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 1330 : 147;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 25219 : 23597;
                case "WASM_NO_GC": return isHigh ? 17436 : 16064;
                case "WASM_NO_MEMORIES": return isHigh ? 2961 : 3137;
                case "WASM_NO_PIECES": return isHigh ? 2179 : 2633;
                case "WASM_NO_WASI": return isHigh ? 6826 : 5207;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7760 : 6693;
                case "WASM_NO_SAVED_START": return isHigh ? 2874 : 3327;
                case "WASM_NO_PAUSE": return isHigh ? 7558 : 7482;
                case "WASM_NO_STACKS": return isHigh ? 7990 : 7771;
                case "WASM_NO_JOIN": return isHigh ? 6543 : 5542;
                case "WASM_NO_SERVICES": return isHigh ? 9117 : 7912;
                case "WASM_NO_TRACES": return isHigh ? 5317 : 5963;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 20218 : 14388;
                case "WASM_NO_URL": return isHigh ? 5192 : 4064;
                case "WASM_NO_LOADER": return isHigh ? 4770 : 4843;
                case "WASM_ATOMICS": return isHigh ? 3099 : 5559;
                case "WASM_SIGNATURES": return isHigh ? 11284 : 9296;
                case "WASM_COMPONENTS": return isHigh ? 94773 : 99924;
                case "WASM_NO_ASYNC": return isHigh ? 19896 : 23286;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
