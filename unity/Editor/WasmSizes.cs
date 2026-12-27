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
                case "FULL": return isHigh ? 195209 : 201359;
                case "TINY": return isHigh ? 122389 : 130604;
                case "WASM_NO_VALIDATOR": return isHigh ? 11668 : 10432;
                case "WASM_NO_SIMD": return isHigh ? 11870 : 10680;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 562 : 1078;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4850 : 4036;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 366 : 702;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23866 : 24648;
                case "WASM_NO_GC": return isHigh ? 19201 : 19421;
                case "WASM_NO_MEMORIES": return isHigh ? 1379 : 2273;
                case "WASM_NO_PIECES": return isHigh ? 1279 : 2435;
                case "WASM_NO_WASI": return isHigh ? 4108 : 4910;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6983 : 6893;
                case "WASM_NO_SAVED_START": return isHigh ? 2106 : 3347;
                case "WASM_NO_PAUSE": return isHigh ? 6415 : 7637;
                case "WASM_NO_STACKS": return isHigh ? 7030 : 7135;
                case "WASM_NO_JOIN": return isHigh ? 6047 : 4924;
                case "WASM_NO_SERVICES": return isHigh ? 24304 : 24723;
                case "WASM_NO_TRACES": return isHigh ? 3403 : 4963;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 20732 : 17425;
                case "WASM_NO_URL": return isHigh ? 3770 : 3500;
                case "WASM_NO_LOADER": return isHigh ? 2937 : 3696;
                case "WASM_ATOMICS": return isHigh ? 3022 : 3215;
                case "WASM_BROWSER": return isHigh ? 134 : 256;
                case "WASM_LOWERED": return isHigh ? 5775 : 7809;
                case "WASM_SIGNATURES": return isHigh ? 9220 : 5076;
                case "WASM_GUESTS": return isHigh ? 36132 : 42548;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 8469 : 12234;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 23706 : 26239;
                case "WASM_COMPONENTS": return isHigh ? 93253 : 98306;
                case "WASM_NO_ASYNC": return isHigh ? 20210 : 20797;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
