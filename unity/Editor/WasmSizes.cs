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
                case "FULL": return isHigh ? 197225 : 201940;
                case "TINY": return isHigh ? 127427 : 138424;
                case "WASM_NO_VALIDATOR": return isHigh ? 10230 : 10567;
                case "WASM_NO_SIMD": return isHigh ? 9919 : 10175;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 732 : 1053;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 3835 : 4450;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 172 : 479;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23182 : 24471;
                case "WASM_NO_GC": return isHigh ? 16518 : 17323;
                case "WASM_NO_MEMORIES": return isHigh ? 1390 : 2420;
                case "WASM_NO_PIECES": return isHigh ? 4699 : 4917;
                case "WASM_NO_LOWERED": return isHigh ? 3350 : 4055;
                case "WASM_NO_WASI": return isHigh ? 3936 : 3698;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6444 : 6147;
                case "WASM_NO_SAVED_START": return isHigh ? 2303 : 2960;
                case "WASM_NO_PAUSE": return isHigh ? 8079 : 8886;
                case "WASM_NO_STACKS": return isHigh ? 6726 : 7106;
                case "WASM_NO_JOIN": return isHigh ? 5188 : 5594;
                case "WASM_NO_SERVICES": return isHigh ? 14924 : 15081;
                case "WASM_NO_FILES": return isHigh ? 8895 : 8308;
                case "WASM_NO_TRACES": return isHigh ? 3628 : 4466;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 402 : 1370;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 24798 : 20777;
                case "WASM_NO_URL": return isHigh ? 5923 : 6172;
                case "WASM_NO_LOADER": return isHigh ? 4862 : 6005;
                case "WASM_ATOMICS": return isHigh ? 2994 : 2195;
                case "WASM_BROWSER": return isHigh ? 707 : 771;
                case "WASM_SIGNATURES": return isHigh ? 9674 : 6113;
                case "WASM_GUESTS": return isHigh ? 46959 : 51605;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 18595 : 20848;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26234 : 26326;
                case "WASM_FAST_JAVASCRIPT": return isHigh ? 173729 : 172908;
                case "WASM_FAST_LUA": return isHigh ? 182266 : 176847;
                case "WASM_COMPILED": return isHigh ? 3345 : 8016;
                case "WASM_COMPONENTS": return isHigh ? 93227 : 101166;
                case "WASM_NO_ASYNC": return isHigh ? 18271 : 22957;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
